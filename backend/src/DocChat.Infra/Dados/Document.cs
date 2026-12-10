using DocChat.Core.Documentos;

namespace DocChat.Infra.Dados;

public class Document
{
    /// <summary>Gerado pelo Npgsql quando o documento é adicionado ao DbContext (UUID versão 7).</summary>
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public required string NomeArquivo { get; set; }

    public int TotalPaginas { get; set; }

    public StatusDocumento Status { get; set; }

    /// <summary>Quando o status é <see cref="StatusDocumento.Erro"/>, o motivo, escrito para quem enviou o arquivo.</summary>
    public string? Erro { get; set; }

    public DateTime CriadoEm { get; set; }

    /// <summary>O PDF enviado, que só existe até o processamento terminar.</summary>
    public DocumentFile? Arquivo { get; set; }

    public List<DocumentPage> Paginas { get; set; } = [];

    public List<Chunk> Trechos { get; set; } = [];
}
