using DocChat.Core.Conversas;

namespace DocChat.Infra.Dados;

public class Message
{
    /// <summary>Gerado pelo Npgsql quando a mensagem é adicionada ao DbContext (UUID versão 7).</summary>
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public PapelDaMensagem Papel { get; set; }

    public required string Conteudo { get; set; }

    /// <summary>Os trechos citados na resposta do assistente. Guardados como JSON na própria mensagem.</summary>
    public List<Fonte> Fontes { get; set; } = [];

    public DateTime CriadoEm { get; set; }
}

/// <summary>
/// Um trecho citado como [Numero] na resposta. O nome do arquivo fica guardado para a citação
/// continuar legível mesmo se o documento for apagado depois.
/// </summary>
public class Fonte
{
    public int Numero { get; set; }

    public Guid DocumentoId { get; set; }

    public required string NomeArquivo { get; set; }

    public int Pagina { get; set; }
}
