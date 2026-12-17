using FundosContaOrdem.Api.Application;
using FundosContaOrdem.Api.Domain;
using FundosContaOrdem.Api.Infrastructure;

// API simulada de fundos conta e ordem — case público de portfólio.
// Todos os dados são fictícios. Ver README.md.
var builder = WebApplication.CreateBuilder(args);

// Persistência atrás de interfaces; nesta fatia, em memória.
// A próxima fatia troca estas implementações por PostgreSQL/EF Core
// sem tocar no serviço de aplicação nem nos endpoints.
builder.Services.AddSingleton<IFundoRepositorio, FundoRepositorioEmMemoria>();
builder.Services.AddSingleton<ICotistaRepositorio, CotistaRepositorioEmMemoria>();
builder.Services.AddSingleton<IMovimentacaoRepositorio, MovimentacaoRepositorioEmMemoria>();
builder.Services.AddSingleton<IIdempotenciaRepositorio, IdempotenciaRepositorioEmMemoria>();
builder.Services.AddSingleton<FundosService>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    servico = "API simulada de fundos conta e ordem",
    aviso = "Case de portfólio com dados fictícios. Nenhum dado real.",
    endpoints = new[]
    {
        "POST /fundos",
        "GET /fundos",
        "POST /cotistas",
        "POST /aportes (header Idempotency-Key)",
        "POST /resgates (header Idempotency-Key)",
        "GET /cotistas/{cotistaId}/posicao/{fundoId}"
    }
}));

app.MapPost("/fundos", (CadastrarFundoRequest request, FundosService service) =>
    Executar(() =>
    {
        var fundo = service.CadastrarFundo(request.Nome, request.CnpjFicticio, request.ValorCota);
        return Results.Created($"/fundos/{fundo.Id}", FundoResponse.De(fundo));
    }));

app.MapGet("/fundos", (FundosService service) =>
    Results.Ok(service.ListarFundos().Select(FundoResponse.De)));

app.MapPost("/cotistas", (CadastrarCotistaRequest request, FundosService service) =>
    Executar(() =>
    {
        var cotista = service.CadastrarCotista(request.Nome, request.DocumentoFicticio);
        return Results.Created($"/cotistas/{cotista.Id}", CotistaResponse.De(cotista));
    }));

app.MapPost("/aportes", (MovimentacaoRequest request, HttpRequest http, FundosService service) =>
    Executar(() =>
    {
        var resultado = service.Aportar(
            request.FundoId, request.CotistaId, request.Valor, ObterChaveIdempotencia(http));
        return RespostaMovimentacao(resultado);
    }));

app.MapPost("/resgates", (MovimentacaoRequest request, HttpRequest http, FundosService service) =>
    Executar(() =>
    {
        var resultado = service.Resgatar(
            request.FundoId, request.CotistaId, request.Valor, ObterChaveIdempotencia(http));
        return RespostaMovimentacao(resultado);
    }));

app.MapGet("/cotistas/{cotistaId:guid}/posicao/{fundoId:guid}",
    (Guid cotistaId, Guid fundoId, FundosService service) =>
        Executar(() =>
        {
            var posicao = service.ConsultarPosicao(cotistaId, fundoId);
            return Results.Ok(new PosicaoResponse(
                posicao.CotistaId, posicao.FundoId, posicao.Cotas,
                posicao.ValorCotaAtual, posicao.SaldoEstimado));
        }));

app.Run();

static string ObterChaveIdempotencia(HttpRequest http)
    => http.Headers.TryGetValue("Idempotency-Key", out var valores)
        ? valores.ToString()
        : string.Empty;

static IResult RespostaMovimentacao(ResultadoMovimentacao resultado)
{
    var corpo = MovimentacaoResponse.De(resultado.Movimentacao, resultado.Repetida);
    // 201 na primeira execução; 200 quando é repetição idempotente.
    return resultado.Repetida
        ? Results.Ok(corpo)
        : Results.Created($"/movimentacoes/{resultado.Movimentacao.Id}", corpo);
}

static IResult Executar(Func<IResult> acao)
{
    try
    {
        return acao();
    }
    catch (ErroDeNegocioException erro)
    {
        var status = erro.Codigo switch
        {
            "fundo_nao_encontrado" or "cotista_nao_encontrado" => StatusCodes.Status404NotFound,
            "idempotencia_conflito" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };

        return Results.Problem(
            title: erro.Message,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["codigo"] = erro.Codigo });
    }
}

public sealed record CadastrarFundoRequest(string Nome, string CnpjFicticio, decimal ValorCota);

public sealed record CadastrarCotistaRequest(string Nome, string DocumentoFicticio);

public sealed record MovimentacaoRequest(Guid FundoId, Guid CotistaId, decimal Valor);

public sealed record FundoResponse(Guid Id, string Nome, string CnpjFicticio, decimal ValorCota)
{
    public static FundoResponse De(Fundo fundo)
        => new(fundo.Id, fundo.Nome, fundo.CnpjFicticio, fundo.ValorCota);
}

public sealed record CotistaResponse(Guid Id, string Nome, string DocumentoFicticio)
{
    public static CotistaResponse De(Cotista cotista)
        => new(cotista.Id, cotista.Nome, cotista.DocumentoFicticio);
}

public sealed record MovimentacaoResponse(
    Guid Id,
    Guid FundoId,
    Guid CotistaId,
    string Tipo,
    decimal Valor,
    decimal Cotas,
    decimal ValorCotaNaOperacao,
    bool Repetida,
    DateTimeOffset CriadaEm)
{
    public static MovimentacaoResponse De(Movimentacao movimentacao, bool repetida)
        => new(
            movimentacao.Id,
            movimentacao.FundoId,
            movimentacao.CotistaId,
            movimentacao.Tipo.ToString(),
            movimentacao.Valor,
            movimentacao.Cotas,
            movimentacao.ValorCotaNaOperacao,
            repetida,
            movimentacao.CriadaEm);
}

public sealed record PosicaoResponse(
    Guid CotistaId,
    Guid FundoId,
    decimal Cotas,
    decimal ValorCotaAtual,
    decimal SaldoEstimado);
