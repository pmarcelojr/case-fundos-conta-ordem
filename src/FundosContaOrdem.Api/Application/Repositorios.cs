using FundosContaOrdem.Api.Domain;

namespace FundosContaOrdem.Api.Application;

/// <summary>
/// Contratos de persistência. Nesta fatia (Fase 1) a implementação é
/// em memória; na fatia seguinte entra PostgreSQL com EF Core atrás
/// destas mesmas interfaces, sem mudar o serviço de aplicação.
/// </summary>
public interface IFundoRepositorio
{
    void Adicionar(Fundo fundo);
    Fundo? ObterPorId(Guid id);
    IReadOnlyList<Fundo> Listar();
}

public interface ICotistaRepositorio
{
    void Adicionar(Cotista cotista);
    Cotista? ObterPorId(Guid id);
}

public interface IMovimentacaoRepositorio
{
    void Adicionar(Movimentacao movimentacao);
    Movimentacao? ObterPorId(Guid id);
    IReadOnlyList<Movimentacao> ListarPorCotistaEFundo(Guid cotistaId, Guid fundoId);
}

/// <summary>
/// Registro de uma chave de idempotência já processada: guarda a
/// "impressão digital" da requisição e a movimentação gerada, para
/// que uma repetição devolva o mesmo resultado sem duplicar nada.
/// </summary>
public sealed record RegistroIdempotencia(string ImpressaoDigital, Guid MovimentacaoId);

public interface IIdempotenciaRepositorio
{
    RegistroIdempotencia? Obter(string chave);
    void Registrar(string chave, RegistroIdempotencia registro);
}
