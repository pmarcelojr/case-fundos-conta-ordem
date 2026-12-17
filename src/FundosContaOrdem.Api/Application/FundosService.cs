using FundosContaOrdem.Api.Domain;

namespace FundosContaOrdem.Api.Application;

/// <summary>Erro de regra de negócio, traduzido para HTTP na borda da API.</summary>
public sealed class ErroDeNegocioException : Exception
{
    public ErroDeNegocioException(string codigo, string mensagem) : base(mensagem)
    {
        Codigo = codigo;
    }

    public string Codigo { get; }
}

/// <summary>
/// Resultado de uma movimentação. <see cref="Repetida"/> indica que a
/// requisição já tinha sido processada com a mesma chave de
/// idempotência e nada novo foi criado.
/// </summary>
public sealed record ResultadoMovimentacao(Movimentacao Movimentacao, bool Repetida);

/// <summary>
/// Serviço de aplicação do case: cadastro de fundos e cotistas,
/// aportes, resgates e consulta de posição, com idempotência nas
/// operações financeiras.
/// </summary>
public sealed class FundosService
{
    private readonly IFundoRepositorio _fundos;
    private readonly ICotistaRepositorio _cotistas;
    private readonly IMovimentacaoRepositorio _movimentacoes;
    private readonly IIdempotenciaRepositorio _idempotencia;

    // Serializa as operações financeiras nesta fatia em memória para
    // que checar a chave de idempotência e registrar a movimentação
    // seja atômico. Com PostgreSQL, isso vira transação + índice
    // único na chave (ver docs/adr/0001-idempotencia.md).
    private readonly object _cadeado = new();

    public FundosService(
        IFundoRepositorio fundos,
        ICotistaRepositorio cotistas,
        IMovimentacaoRepositorio movimentacoes,
        IIdempotenciaRepositorio idempotencia)
    {
        _fundos = fundos;
        _cotistas = cotistas;
        _movimentacoes = movimentacoes;
        _idempotencia = idempotencia;
    }

    public Fundo CadastrarFundo(string nome, string cnpjFicticio, decimal valorCota)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new ErroDeNegocioException("nome_obrigatorio", "O nome do fundo é obrigatório.");

        if (valorCota <= 0)
            throw new ErroDeNegocioException("valor_cota_invalido", "O valor da cota deve ser positivo.");

        var fundo = new Fundo(Guid.NewGuid(), nome.Trim(), cnpjFicticio?.Trim() ?? string.Empty, valorCota);
        _fundos.Adicionar(fundo);
        return fundo;
    }

    public IReadOnlyList<Fundo> ListarFundos() => _fundos.Listar();

    public Cotista CadastrarCotista(string nome, string documentoFicticio)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new ErroDeNegocioException("nome_obrigatorio", "O nome do cotista é obrigatório.");

        var cotista = new Cotista(Guid.NewGuid(), nome.Trim(), documentoFicticio?.Trim() ?? string.Empty);
        _cotistas.Adicionar(cotista);
        return cotista;
    }

    public ResultadoMovimentacao Aportar(Guid fundoId, Guid cotistaId, decimal valor, string chaveIdempotencia)
        => Movimentar(TipoMovimentacao.Aporte, fundoId, cotistaId, valor, chaveIdempotencia);

    public ResultadoMovimentacao Resgatar(Guid fundoId, Guid cotistaId, decimal valor, string chaveIdempotencia)
        => Movimentar(TipoMovimentacao.Resgate, fundoId, cotistaId, valor, chaveIdempotencia);

    public Posicao ConsultarPosicao(Guid cotistaId, Guid fundoId)
    {
        var fundo = ObterFundoOuFalhar(fundoId);
        ObterCotistaOuFalhar(cotistaId);

        var cotas = CalcularCotas(cotistaId, fundoId);
        return new Posicao(cotistaId, fundoId, cotas, fundo.ValorCota, cotas * fundo.ValorCota);
    }

    private ResultadoMovimentacao Movimentar(
        TipoMovimentacao tipo,
        Guid fundoId,
        Guid cotistaId,
        decimal valor,
        string chaveIdempotencia)
    {
        if (string.IsNullOrWhiteSpace(chaveIdempotencia))
            throw new ErroDeNegocioException(
                "idempotencia_obrigatoria",
                "O header Idempotency-Key é obrigatório em aporte e resgate.");

        if (valor <= 0)
            throw new ErroDeNegocioException("valor_invalido", "O valor deve ser positivo.");

        var impressaoDigital = $"{tipo}|{fundoId}|{cotistaId}|{valor}";

        lock (_cadeado)
        {
            var registroExistente = _idempotencia.Obter(chaveIdempotencia);
            if (registroExistente is not null)
            {
                if (registroExistente.ImpressaoDigital != impressaoDigital)
                    throw new ErroDeNegocioException(
                        "idempotencia_conflito",
                        "A chave de idempotência já foi usada com outros dados.");

                var movimentacaoExistente = _movimentacoes.ObterPorId(registroExistente.MovimentacaoId)
                    ?? throw new InvalidOperationException("Movimentação da chave de idempotência não encontrada.");

                return new ResultadoMovimentacao(movimentacaoExistente, Repetida: true);
            }

            var fundo = ObterFundoOuFalhar(fundoId);
            ObterCotistaOuFalhar(cotistaId);

            var cotas = valor / fundo.ValorCota;

            if (tipo == TipoMovimentacao.Resgate)
            {
                var cotasDisponiveis = CalcularCotas(cotistaId, fundoId);
                if (cotas > cotasDisponiveis)
                    throw new ErroDeNegocioException(
                        "saldo_insuficiente",
                        "O cotista não tem cotas suficientes para este resgate.");
            }

            var movimentacao = new Movimentacao(
                Guid.NewGuid(),
                fundoId,
                cotistaId,
                tipo,
                valor,
                cotas,
                fundo.ValorCota,
                chaveIdempotencia,
                DateTimeOffset.UtcNow);

            _movimentacoes.Adicionar(movimentacao);
            _idempotencia.Registrar(chaveIdempotencia, new RegistroIdempotencia(impressaoDigital, movimentacao.Id));

            return new ResultadoMovimentacao(movimentacao, Repetida: false);
        }
    }

    private decimal CalcularCotas(Guid cotistaId, Guid fundoId)
    {
        decimal total = 0;
        foreach (var movimentacao in _movimentacoes.ListarPorCotistaEFundo(cotistaId, fundoId))
        {
            total += movimentacao.Tipo == TipoMovimentacao.Aporte
                ? movimentacao.Cotas
                : -movimentacao.Cotas;
        }

        return total;
    }

    private Fundo ObterFundoOuFalhar(Guid fundoId)
        => _fundos.ObterPorId(fundoId)
           ?? throw new ErroDeNegocioException("fundo_nao_encontrado", "Fundo não encontrado.");

    private Cotista ObterCotistaOuFalhar(Guid cotistaId)
        => _cotistas.ObterPorId(cotistaId)
           ?? throw new ErroDeNegocioException("cotista_nao_encontrado", "Cotista não encontrado.");
}
