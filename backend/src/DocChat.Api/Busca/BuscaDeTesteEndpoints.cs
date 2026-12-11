using System.Security.Claims;
using DocChat.Api.IA;
using DocChat.Api.Usuarios;
using DocChat.Core.Conversas;
using DocChat.Infra.Busca;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace DocChat.Api.Busca;

public record TrechoEncontradoResponse(
    Guid DocumentoId, string NomeArquivo, int Pagina, int Ordem, double Similaridade, string Conteudo);

/// <summary>
/// Mostra os trechos que a busca encontra para uma pergunta, para conferir se ela está boa antes
/// de ligar o LLM. Só existe em desenvolvimento (ver Program.cs).
/// </summary>
public static class BuscaDeTesteEndpoints
{
    public static IEndpointRouteBuilder MapBuscaDeTeste(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dev/busca", Buscar)
            .WithTags("Desenvolvimento")
            .WithSummary("Trechos mais parecidos com a pergunta, entre os documentos de quem está logado")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }

    /// <param name="documento">Opcional e repetível (?documento=...&amp;documento=...): limita a busca a esses documentos.</param>
    private static async Task<Results<Ok<List<TrechoEncontradoResponse>>, ValidationProblem>> Buscar(
        string? pergunta, Guid[]? documento, ClaimsPrincipal principal, BuscaDeTrechos busca,
        IOptions<OpcoesDeIA> opcoes, CancellationToken ct)
    {
        pergunta = pergunta?.Trim();
        if (string.IsNullOrEmpty(pergunta) || pergunta.Length > RegrasDeConversa.TamanhoMaximoDaPergunta)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["pergunta"] = [$"Informe uma pergunta com até {RegrasDeConversa.TamanhoMaximoDaPergunta} caracteres."],
            });
        }

        var trechos = await busca.BuscarAsync(
            principal.ObterIdDoUsuario(), pergunta, opcoes.Value.TrechosPorBusca, documento, ct);

        return TypedResults.Ok(trechos
            .Select(t => new TrechoEncontradoResponse(
                t.DocumentoId, t.NomeArquivo, t.Pagina, t.Ordem, Math.Round(t.Similaridade, 3), t.Conteudo))
            .ToList());
    }
}
