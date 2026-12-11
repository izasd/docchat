namespace DocChat.Infra.Dados;

public class Conversation
{
    /// <summary>Gerado pelo Npgsql quando a conversa é adicionada ao DbContext (UUID versão 7).</summary>
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>"Nova conversa" até a primeira pergunta, que vira o título.</summary>
    public required string Titulo { get; set; }

    /// <summary>
    /// Os documentos em que a conversa procura; vazio, procura em todos os da pessoa. Uma lista
    /// (uuid[]) e não uma tabela com chave estrangeira: se um documento escolhido for apagado, a
    /// conversa continua limitada aos que sobraram, em vez de passar a procurar em todos.
    /// </summary>
    public List<Guid> DocumentoIds { get; set; } = [];

    public DateTime CriadoEm { get; set; }

    public List<Message> Mensagens { get; set; } = [];
}
