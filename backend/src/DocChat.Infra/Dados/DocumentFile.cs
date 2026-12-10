namespace DocChat.Infra.Dados;

/// <summary>
/// O PDF enviado, guardado só enquanto o documento espera o processamento em segundo plano: é
/// apagado quando ele termina. Por estar no banco, um documento na fila não se perde se a API
/// reiniciar.
/// </summary>
/// <remarks>
/// Fica numa tabela separada para que listar e ler documentos nunca carregue os bytes do arquivo
/// (até 20 MB) junto.
/// </remarks>
public class DocumentFile
{
    public Guid DocumentId { get; set; }

    public required byte[] Conteudo { get; set; }
}
