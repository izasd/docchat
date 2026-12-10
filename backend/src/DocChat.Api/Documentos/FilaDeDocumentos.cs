using System.Threading.Channels;

namespace DocChat.Api.Documentos;

/// <summary>
/// Os documentos esperando processamento: a rota de upload escreve, o
/// <see cref="ProcessamentoEmSegundoPlano"/> lê.
/// </summary>
/// <remarks>
/// A fila fica na memória e guarda só o id. O PDF e o status ficam no banco, então nada se perde
/// se a API reiniciar: ao subir, ela coloca de volta na fila os documentos que ficaram pendentes.
/// </remarks>
public class FilaDeDocumentos
{
    private readonly Channel<Guid> _canal = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    // Numa fila sem limite, TryWrite só falha depois de Complete, que nunca é chamado.
    public void Enfileirar(Guid documentoId) => _canal.Writer.TryWrite(documentoId);

    public IAsyncEnumerable<Guid> LerAsync(CancellationToken ct) => _canal.Reader.ReadAllAsync(ct);
}
