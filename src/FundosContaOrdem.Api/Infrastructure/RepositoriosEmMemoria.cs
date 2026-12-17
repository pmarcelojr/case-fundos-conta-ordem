using System.Collections.Concurrent;
using FundosContaOrdem.Api.Application;
using FundosContaOrdem.Api.Domain;

namespace FundosContaOrdem.Api.Infrastructure;

/// <summary>
/// Implementações em memória dos repositórios, suficientes para a
/// Fase 1 (MVP). Na fatia seguinte serão substituídas por PostgreSQL
/// com EF Core atrás das mesmas interfaces.
/// </summary>
public sealed class FundoRepositorioEmMemoria : IFundoRepositorio
{
    private readonly ConcurrentDictionary<Guid, Fundo> _fundos = new();

    public void Adicionar(Fundo fundo) => _fundos[fundo.Id] = fundo;

    public Fundo? ObterPorId(Guid id)
        => _fundos.TryGetValue(id, out var fundo) ? fundo : null;

    public IReadOnlyList<Fundo> Listar()
        => _fundos.Values.OrderBy(f => f.Nome).ToList();
}

public sealed class CotistaRepositorioEmMemoria : ICotistaRepositorio
{
    private readonly ConcurrentDictionary<Guid, Cotista> _cotistas = new();

    public void Adicionar(Cotista cotista) => _cotistas[cotista.Id] = cotista;

    public Cotista? ObterPorId(Guid id)
        => _cotistas.TryGetValue(id, out var cotista) ? cotista : null;
}

public sealed class MovimentacaoRepositorioEmMemoria : IMovimentacaoRepositorio
{
    private readonly ConcurrentDictionary<Guid, Movimentacao> _movimentacoes = new();

    public void Adicionar(Movimentacao movimentacao) => _movimentacoes[movimentacao.Id] = movimentacao;

    public Movimentacao? ObterPorId(Guid id)
        => _movimentacoes.TryGetValue(id, out var movimentacao) ? movimentacao : null;

    public IReadOnlyList<Movimentacao> ListarPorCotistaEFundo(Guid cotistaId, Guid fundoId)
        => _movimentacoes.Values
            .Where(m => m.CotistaId == cotistaId && m.FundoId == fundoId)
            .OrderBy(m => m.CriadaEm)
            .ToList();
}

public sealed class IdempotenciaRepositorioEmMemoria : IIdempotenciaRepositorio
{
    private readonly ConcurrentDictionary<string, RegistroIdempotencia> _registros = new();

    public RegistroIdempotencia? Obter(string chave)
        => _registros.TryGetValue(chave, out var registro) ? registro : null;

    public void Registrar(string chave, RegistroIdempotencia registro)
        => _registros[chave] = registro;
}
