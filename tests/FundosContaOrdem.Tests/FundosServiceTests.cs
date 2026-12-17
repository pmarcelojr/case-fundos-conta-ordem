using FundosContaOrdem.Api.Application;
using FundosContaOrdem.Api.Domain;
using FundosContaOrdem.Api.Infrastructure;
using Xunit;

namespace FundosContaOrdem.Tests;

public sealed class FundosServiceTests
{
    private readonly FundosService _service;
    private readonly Fundo _fundo;
    private readonly Cotista _cotista;

    public FundosServiceTests()
    {
        _service = new FundosService(
            new FundoRepositorioEmMemoria(),
            new CotistaRepositorioEmMemoria(),
            new MovimentacaoRepositorioEmMemoria(),
            new IdempotenciaRepositorioEmMemoria());

        _fundo = _service.CadastrarFundo("Fundo Exemplo Conta e Ordem", "00.000.000/0001-00", valorCota: 2.50m);
        _cotista = _service.CadastrarCotista("Cotista Exemplo", "000.000.000-00");
    }

    [Fact]
    public void Aporte_CriaMovimentacao_EAtualizaPosicao()
    {
        var resultado = _service.Aportar(_fundo.Id, _cotista.Id, valor: 1_000m, "chave-aporte-1");

        Assert.False(resultado.Repetida);
        Assert.Equal(TipoMovimentacao.Aporte, resultado.Movimentacao.Tipo);
        Assert.Equal(400m, resultado.Movimentacao.Cotas); // 1000 / 2,50

        var posicao = _service.ConsultarPosicao(_cotista.Id, _fundo.Id);
        Assert.Equal(400m, posicao.Cotas);
        Assert.Equal(1_000m, posicao.SaldoEstimado);
    }

    [Fact]
    public void Aporte_ComMesmaChaveDeIdempotencia_NaoDuplicaMovimentacao()
    {
        var primeiro = _service.Aportar(_fundo.Id, _cotista.Id, valor: 1_000m, "chave-repetida");
        var repetido = _service.Aportar(_fundo.Id, _cotista.Id, valor: 1_000m, "chave-repetida");

        Assert.False(primeiro.Repetida);
        Assert.True(repetido.Repetida);
        Assert.Equal(primeiro.Movimentacao.Id, repetido.Movimentacao.Id);

        // A posição reflete um único aporte, não dois.
        var posicao = _service.ConsultarPosicao(_cotista.Id, _fundo.Id);
        Assert.Equal(400m, posicao.Cotas);
    }

    [Fact]
    public void Aporte_ComMesmaChaveEDadosDiferentes_RetornaConflito()
    {
        _service.Aportar(_fundo.Id, _cotista.Id, valor: 1_000m, "chave-conflito");

        var erro = Assert.Throws<ErroDeNegocioException>(
            () => _service.Aportar(_fundo.Id, _cotista.Id, valor: 500m, "chave-conflito"));

        Assert.Equal("idempotencia_conflito", erro.Codigo);
    }

    [Fact]
    public void Aporte_SemChaveDeIdempotencia_EhRejeitado()
    {
        var erro = Assert.Throws<ErroDeNegocioException>(
            () => _service.Aportar(_fundo.Id, _cotista.Id, valor: 100m, string.Empty));

        Assert.Equal("idempotencia_obrigatoria", erro.Codigo);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-100")]
    public void Aporte_ComValorNaoPositivo_EhRejeitado(string valorTexto)
    {
        var valor = decimal.Parse(valorTexto, System.Globalization.CultureInfo.InvariantCulture);
        var erro = Assert.Throws<ErroDeNegocioException>(
            () => _service.Aportar(_fundo.Id, _cotista.Id, valor, "chave-valor-invalido"));

        Assert.Equal("valor_invalido", erro.Codigo);
    }

    [Fact]
    public void Aporte_EmFundoInexistente_EhRejeitado()
    {
        var erro = Assert.Throws<ErroDeNegocioException>(
            () => _service.Aportar(Guid.NewGuid(), _cotista.Id, valor: 100m, "chave-fundo-inexistente"));

        Assert.Equal("fundo_nao_encontrado", erro.Codigo);
    }

    [Fact]
    public void Aporte_DeCotistaInexistente_EhRejeitado()
    {
        var erro = Assert.Throws<ErroDeNegocioException>(
            () => _service.Aportar(_fundo.Id, Guid.NewGuid(), valor: 100m, "chave-cotista-inexistente"));

        Assert.Equal("cotista_nao_encontrado", erro.Codigo);
    }

    [Fact]
    public void Resgate_ComSaldo_ReduzPosicao()
    {
        _service.Aportar(_fundo.Id, _cotista.Id, valor: 1_000m, "chave-aporte-resgate");

        var resgate = _service.Resgatar(_fundo.Id, _cotista.Id, valor: 250m, "chave-resgate-1");

        Assert.Equal(TipoMovimentacao.Resgate, resgate.Movimentacao.Tipo);
        Assert.Equal(100m, resgate.Movimentacao.Cotas); // 250 / 2,50

        var posicao = _service.ConsultarPosicao(_cotista.Id, _fundo.Id);
        Assert.Equal(300m, posicao.Cotas);
        Assert.Equal(750m, posicao.SaldoEstimado);
    }

    [Fact]
    public void Resgate_SemSaldoSuficiente_EhRejeitado()
    {
        _service.Aportar(_fundo.Id, _cotista.Id, valor: 100m, "chave-aporte-pequeno");

        var erro = Assert.Throws<ErroDeNegocioException>(
            () => _service.Resgatar(_fundo.Id, _cotista.Id, valor: 200m, "chave-resgate-sem-saldo"));

        Assert.Equal("saldo_insuficiente", erro.Codigo);
    }

    [Fact]
    public void Resgate_ComMesmaChaveDeIdempotencia_NaoDuplicaMovimentacao()
    {
        _service.Aportar(_fundo.Id, _cotista.Id, valor: 1_000m, "chave-aporte-base");

        var primeiro = _service.Resgatar(_fundo.Id, _cotista.Id, valor: 250m, "chave-resgate-repetido");
        var repetido = _service.Resgatar(_fundo.Id, _cotista.Id, valor: 250m, "chave-resgate-repetido");

        Assert.True(repetido.Repetida);
        Assert.Equal(primeiro.Movimentacao.Id, repetido.Movimentacao.Id);

        var posicao = _service.ConsultarPosicao(_cotista.Id, _fundo.Id);
        Assert.Equal(300m, posicao.Cotas);
    }

    [Fact]
    public void Posicao_SemMovimentacoes_RetornaZero()
    {
        var posicao = _service.ConsultarPosicao(_cotista.Id, _fundo.Id);

        Assert.Equal(0m, posicao.Cotas);
        Assert.Equal(0m, posicao.SaldoEstimado);
    }
}
