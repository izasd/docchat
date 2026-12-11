using System.Diagnostics;
using System.Net.ServerSentEvents;
using System.Security.Claims;
using DocChat.Api.Usuarios;
using DocChat.Core.Conversas;
using DocChat.Infra.Dados;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DocChat.Api.Conversas;

public static class ConversaEndpoints
{
    public static IEndpointRouteBuilder MapConversaEndpoints(this IEndpointRouteBuilder app)
    {
        var conversas = app.MapGroup("/api/conversas")
            .WithTags("Conversas")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        conversas.MapPost("/", Criar)
            .WithSummary("Cria uma conversa, que pode ficar limitada a alguns documentos");

        conversas.MapGet("/", Listar)
            .WithSummary("Lista as conversas de quem está logado, da mais recente para a mais antiga");

        conversas.MapGet("/{id:guid}", Obter)
            .WithSummary("A conversa com todas as mensagens")
            .ProducesProblem(StatusCodes.Status404NotFound);

        conversas.MapPost("/{id:guid}/mensagens", Perguntar)
            .WithSummary("Faz uma pergunta e recebe a resposta aos poucos, em Server-Sent Events")
            .WithDescription(
                "Eventos: \"texto\" ({ texto }) para cada pedaço da resposta; \"fim\" (a mensagem gravada, " +
                "com as fontes citadas) quando ela termina; ou \"erro\" ({ mensagem }) se a IA falhar, e " +
                "aí nada é gravado.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<Results<Created<ConversaResponse>, ValidationProblem>> Criar(
        CriarConversaRequest? corpo, ClaimsPrincipal principal, AppDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var usuarioId = principal.ObterIdDoUsuario();
        var documentos = (corpo?.Documentos ?? []).Distinct().ToList();

        if (documentos.Count > RegrasDeConversa.MaximoDeDocumentos)
        {
            return Erro("documentos", $"Escolha no máximo {RegrasDeConversa.MaximoDeDocumentos} documentos.");
        }

        if (documentos.Count > 0)
        {
            var encontrados = await db.Documents.CountAsync(d => d.UserId == usuarioId && documentos.Contains(d.Id), ct);

            if (encontrados != documentos.Count)
            {
                return Erro("documentos", "Algum dos documentos escolhidos não foi encontrado.");
            }
        }

        var conversa = new Conversation
        {
            UserId = usuarioId,
            Titulo = RegrasDeConversa.TituloPadrao,
            DocumentoIds = documentos,
            CriadoEm = relogio.GetUtcNow().UtcDateTime,
        };

        db.Conversations.Add(conversa);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/conversas/{conversa.Id}", ConversaResponse.De(conversa));
    }

    private static async Task<Ok<List<ConversaResponse>>> Listar(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var usuarioId = principal.ObterIdDoUsuario();

        var conversas = await db.Conversations
            .AsNoTracking()
            .Where(c => c.UserId == usuarioId)
            .OrderByDescending(c => c.CriadoEm)
            .ToListAsync(ct);

        return TypedResults.Ok(conversas.Select(ConversaResponse.De).ToList());
    }

    private static async Task<Results<Ok<ConversaComMensagensResponse>, ProblemHttpResult>> Obter(
        Guid id, ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var usuarioId = principal.ObterIdDoUsuario();

        var conversa = await db.Conversations
            .AsNoTracking()
            .Include(c => c.Mensagens.OrderBy(m => m.CriadoEm).ThenBy(m => m.Id))
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == usuarioId, ct);

        if (conversa is null)
        {
            return ConversaNaoEncontrada();
        }

        return TypedResults.Ok(new ConversaComMensagensResponse(
            conversa.Id, conversa.Titulo, conversa.DocumentoIds, conversa.CriadoEm,
            conversa.Mensagens.Select(MensagemResponse.De).ToList()));
    }

    private static async Task<Results<ServerSentEventsResult<object>, ValidationProblem, ProblemHttpResult>> Perguntar(
        Guid id, PerguntaRequest? corpo, ClaimsPrincipal principal, AppDbContext db,
        AssistenteDeConversas assistente, CancellationToken ct)
    {
        var pergunta = RegrasDeConversa.NormalizarPergunta(corpo?.Pergunta);

        if (pergunta is null || pergunta.Length > RegrasDeConversa.TamanhoMaximoDaPergunta)
        {
            return Erro("pergunta", $"Escreva uma pergunta com até {RegrasDeConversa.TamanhoMaximoDaPergunta} caracteres.");
        }

        var usuarioId = principal.ObterIdDoUsuario();
        var conversa = await db.Conversations.FirstOrDefaultAsync(c => c.Id == id && c.UserId == usuarioId, ct);

        if (conversa is null)
        {
            return ConversaNaoEncontrada();
        }

        // Sem nenhum trecho pronto não há o que perguntar ao modelo. Um erro aqui é mais claro (e
        // não gasta cota) do que uma resposta "não encontrei" gravada na conversa.
        var trechos = db.Chunks.Where(t => t.Documento.UserId == usuarioId);
        if (conversa.DocumentoIds.Count > 0)
        {
            var documentos = conversa.DocumentoIds;
            trechos = trechos.Where(t => documentos.Contains(t.DocumentId));
        }

        if (!await trechos.AnyAsync(ct))
        {
            return TypedResults.Problem(detail: RegrasDeConversa.MensagemSemDocumentos, statusCode: StatusCodes.Status409Conflict);
        }

        // Daqui em diante a resposta já começou (status 200): os erros chegam como evento "erro".
        return TypedResults.ServerSentEvents(ParaEventos(assistente.ResponderAsync(conversa, pergunta, ct)));
    }

    private static async IAsyncEnumerable<SseItem<object>> ParaEventos(IAsyncEnumerable<EventoDaResposta> eventos)
    {
        await foreach (var evento in eventos)
        {
            yield return evento switch
            {
                PedacoDaResposta pedaco => new SseItem<object>(pedaco, "texto"),
                RespostaConcluida concluida => new SseItem<object>(concluida.Mensagem, "fim"),
                FalhaNaResposta falha => new SseItem<object>(falha, "erro"),
                _ => throw new UnreachableException($"Evento desconhecido: {evento.GetType().Name}"),
            };
        }
    }

    private static ValidationProblem Erro(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] });

    // Também para conversas de outras pessoas: a resposta não revela que elas existem.
    private static ProblemHttpResult ConversaNaoEncontrada() =>
        TypedResults.Problem(detail: "Conversa não encontrada.", statusCode: StatusCodes.Status404NotFound);
}
