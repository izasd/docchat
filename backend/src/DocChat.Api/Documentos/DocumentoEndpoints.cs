using System.Security.Claims;
using DocChat.Api.Usuarios;
using DocChat.Core.Documentos;
using DocChat.Infra.Dados;
using DocChat.Infra.Pdf;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DocChat.Api.Documentos;

public static class DocumentoEndpoints
{
    // Um pouco acima do limite do arquivo, para caber o resto do formulário multipart. Corpos
    // maiores que isso o servidor recusa (413) sem nem ler.
    private const long TamanhoMaximoDaRequisicao = RegrasDeDocumento.TamanhoMaximoEmBytes + 1024 * 1024;

    public static IEndpointRouteBuilder MapDocumentoEndpoints(this IEndpointRouteBuilder app)
    {
        var documentos = app.MapGroup("/api/documentos")
            .WithTags("Documentos")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        documentos.MapPost("/", Enviar)
            .WithSummary("Recebe um PDF (campo \"arquivo\" de um formulário multipart) e o coloca na fila para ser preparado para a busca")
            // O login vai no cabeçalho Authorization, não em cookie, então não há o que proteger
            // contra CSRF com token antiforgery.
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(TamanhoMaximoDaRequisicao))
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);

        documentos.MapGet("/", Listar)
            .WithSummary("Lista os documentos de quem está logado, do mais recente para o mais antigo");

        documentos.MapGet("/{id:guid}", Obter)
            .WithSummary("Detalhes e status de um documento")
            .ProducesProblem(StatusCodes.Status404NotFound);

        documentos.MapDelete("/{id:guid}", Apagar)
            .WithSummary("Apaga o documento, as páginas e os trechos")
            .ProducesProblem(StatusCodes.Status404NotFound);

        documentos.MapGet("/{id:guid}/paginas/{pagina:int}", ObterPagina)
            .WithSummary("Texto de uma página, para abrir a fonte citada numa resposta")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<Results<Accepted<DocumentoResponse>, ValidationProblem, ProblemHttpResult>> Enviar(
        IFormFile? arquivo, ClaimsPrincipal principal, AppDbContext db, FilaDeDocumentos fila,
        TimeProvider relogio, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0)
        {
            return ErroNoArquivo("Envie um arquivo PDF no campo \"arquivo\".");
        }

        if (arquivo.Length > RegrasDeDocumento.TamanhoMaximoEmBytes)
        {
            return TypedResults.Problem(
                detail: $"O arquivo passa do limite de {RegrasDeDocumento.TamanhoMaximoEmMegabytes} MB.",
                statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        var conteudo = new byte[arquivo.Length];
        await using (var leitura = arquivo.OpenReadStream())
        {
            await leitura.ReadExactlyAsync(conteudo, ct);
        }

        if (!LeitorDePdf.TentarAbrir(conteudo, out var totalPaginas, out var erro))
        {
            return ErroNoArquivo(erro);
        }

        if (totalPaginas > RegrasDeDocumento.MaximoDePaginas)
        {
            return ErroNoArquivo($"O PDF tem {totalPaginas} páginas; o limite é {RegrasDeDocumento.MaximoDePaginas}.");
        }

        var documento = new Document
        {
            UserId = principal.ObterIdDoUsuario(),
            NomeArquivo = RegrasDeDocumento.NormalizarNomeArquivo(arquivo.FileName),
            TotalPaginas = totalPaginas,
            Status = StatusDocumento.Pendente,
            CriadoEm = relogio.GetUtcNow().UtcDateTime,
            Arquivo = new DocumentFile { Conteudo = conteudo },
        };

        db.Documents.Add(documento);
        await db.SaveChangesAsync(ct);

        // Texto, trechos e embeddings ficam para o processamento em segundo plano. Quem enviou
        // acompanha pelo status do documento (Location aponta para ele).
        fila.Enfileirar(documento.Id);

        return TypedResults.Accepted($"/api/documentos/{documento.Id}", DocumentoResponse.De(documento));
    }

    private static async Task<Ok<List<DocumentoResponse>>> Listar(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var usuarioId = principal.ObterIdDoUsuario();

        var documentos = await db.Documents
            .AsNoTracking()
            .Where(d => d.UserId == usuarioId)
            .OrderByDescending(d => d.CriadoEm)
            .ToListAsync(ct);

        return TypedResults.Ok(documentos.Select(DocumentoResponse.De).ToList());
    }

    private static async Task<Results<Ok<DocumentoResponse>, ProblemHttpResult>> Obter(
        Guid id, ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var usuarioId = principal.ObterIdDoUsuario();

        var documento = await db.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id && d.UserId == usuarioId, ct);

        return documento is null ? DocumentoNaoEncontrado() : TypedResults.Ok(DocumentoResponse.De(documento));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Apagar(
        Guid id, ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var usuarioId = principal.ObterIdDoUsuario();

        // Páginas, trechos e o PDF (se ainda estiver na fila) vão junto, pelas chaves estrangeiras
        // com exclusão em cascata. Se o documento estiver sendo processado, o processamento descarta
        // o resultado ao terminar.
        var apagados = await db.Documents
            .Where(d => d.Id == id && d.UserId == usuarioId)
            .ExecuteDeleteAsync(ct);

        return apagados == 0 ? DocumentoNaoEncontrado() : TypedResults.NoContent();
    }

    private static async Task<Results<Ok<PaginaResponse>, ProblemHttpResult>> ObterPagina(
        Guid id, int pagina, ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var usuarioId = principal.ObterIdDoUsuario();

        var encontrado = await db.Documents
            .AsNoTracking()
            .Where(d => d.Id == id && d.UserId == usuarioId)
            .Select(d => new
            {
                d.NomeArquivo,
                d.TotalPaginas,
                Texto = d.Paginas.Where(p => p.Numero == pagina).Select(p => p.Texto).FirstOrDefault(),
            })
            .FirstOrDefaultAsync(ct);

        if (encontrado is null)
        {
            return DocumentoNaoEncontrado();
        }

        if (encontrado.Texto is null)
        {
            return TypedResults.Problem(
                detail: $"Este documento não tem a página {pagina}.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return TypedResults.Ok(new PaginaResponse(id, encontrado.NomeArquivo, pagina, encontrado.TotalPaginas, encontrado.Texto));
    }

    private static ValidationProblem ErroNoArquivo(string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["arquivo"] = [mensagem] });

    // Também para documentos de outras pessoas: a resposta não revela que eles existem.
    private static ProblemHttpResult DocumentoNaoEncontrado() =>
        TypedResults.Problem(detail: "Documento não encontrado.", statusCode: StatusCodes.Status404NotFound);
}
