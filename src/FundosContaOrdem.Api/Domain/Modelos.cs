namespace FundosContaOrdem.Api.Domain;

/// <summary>
/// Fundo de investimento fictício oferecido na plataforma simulada.
/// </summary>
public sealed class Fundo
{
    public Fundo(Guid id, string nome, string cnpjFicticio, decimal valorCota)
    {
        Id = id;
        Nome = nome;
        CnpjFicticio = cnpjFicticio;
        ValorCota = valorCota;
    }

    public Guid Id { get; }
    public string Nome { get; }
    public string CnpjFicticio { get; }

    /// <summary>Valor da cota usado para converter valor financeiro em cotas.</summary>
    public decimal ValorCota { get; }
}

/// <summary>
/// Investidor fictício (cotista) da plataforma simulada.
/// </summary>
public sealed class Cotista
{
    public Cotista(Guid id, string nome, string documentoFicticio)
    {
        Id = id;
        Nome = nome;
        DocumentoFicticio = documentoFicticio;
    }

    public Guid Id { get; }
    public string Nome { get; }
    public string DocumentoFicticio { get; }
}

public enum TipoMovimentacao
{
    Aporte,
    Resgate
}

/// <summary>
/// Movimentação financeira registrada: aporte (compra de cotas) ou
/// resgate (venda de cotas). É imutável depois de criada.
/// </summary>
public sealed class Movimentacao
{
    public Movimentacao(
        Guid id,
        Guid fundoId,
        Guid cotistaId,
        TipoMovimentacao tipo,
        decimal valor,
        decimal cotas,
        decimal valorCotaNaOperacao,
        string chaveIdempotencia,
        DateTimeOffset criadaEm)
    {
        Id = id;
        FundoId = fundoId;
        CotistaId = cotistaId;
        Tipo = tipo;
        Valor = valor;
        Cotas = cotas;
        ValorCotaNaOperacao = valorCotaNaOperacao;
        ChaveIdempotencia = chaveIdempotencia;
        CriadaEm = criadaEm;
    }

    public Guid Id { get; }
    public Guid FundoId { get; }
    public Guid CotistaId { get; }
    public TipoMovimentacao Tipo { get; }
    public decimal Valor { get; }
    public decimal Cotas { get; }
    public decimal ValorCotaNaOperacao { get; }
    public string ChaveIdempotencia { get; }
    public DateTimeOffset CriadaEm { get; }
}

/// <summary>
/// Posição consolidada de um cotista em um fundo, calculada a partir
/// das movimentações (aportes somam cotas, resgates subtraem).
/// </summary>
public sealed record Posicao(
    Guid CotistaId,
    Guid FundoId,
    decimal Cotas,
    decimal ValorCotaAtual,
    decimal SaldoEstimado);
