using DocChat.Core.Conversas;
using DocChat.Infra.Dados;

namespace DocChat.Api.Conversas;

/// <param name="Documentos">Opcional: limita a conversa a esses documentos. Vazio, ela procura em todos.</param>
public record CriarConversaRequest(Guid[]? Documentos);

public record PerguntaRequest(string? Pergunta);

public record ConversaResponse(Guid Id, string Titulo, List<Guid> Documentos, DateTime CriadoEm)
{
    public static ConversaResponse De(Conversation conversa) =>
        new(conversa.Id, conversa.Titulo, conversa.DocumentoIds, conversa.CriadoEm);
}

public record ConversaComMensagensResponse(
    Guid Id, string Titulo, List<Guid> Documentos, DateTime CriadoEm, List<MensagemResponse> Mensagens);

public record MensagemResponse(Guid Id, PapelDaMensagem Papel, string Conteudo, List<FonteResponse> Fontes, DateTime CriadoEm)
{
    public static MensagemResponse De(Message mensagem) => new(
        mensagem.Id,
        mensagem.Papel,
        mensagem.Conteudo,
        mensagem.Fontes.Select(f => new FonteResponse(f.Numero, f.DocumentoId, f.NomeArquivo, f.Pagina)).ToList(),
        mensagem.CriadoEm);
}

/// <param name="Numero">O número citado no texto da resposta, como em "[2]".</param>
/// <param name="Pagina">Para abrir a fonte: GET /api/documentos/{DocumentoId}/paginas/{Pagina}.</param>
public record FonteResponse(int Numero, Guid DocumentoId, string NomeArquivo, int Pagina);
