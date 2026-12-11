using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace DocChat.IntegrationTests.Infraestrutura;

/// <summary>
/// Modelo de chat falso, para os testes não dependerem da API de IA nem gastarem cota. Devolve a
/// resposta combinada em pedaços de poucas letras, como os tokens de um modelo de verdade, e guarda
/// as mensagens que recebeu para o teste conferir o prompt.
/// </summary>
public sealed class ChatDeTeste : IChatClient
{
    private const int LetrasPorPedaco = 4;

    private volatile string _resposta = "Resposta de teste [1].";
    private int _falharNoMeio;

    /// <summary>As mensagens de cada chamada, na ordem.</summary>
    public ConcurrentQueue<IReadOnlyList<ChatMessage>> Pedidos { get; } = new();

    /// <summary>A resposta das próximas chamadas.</summary>
    public void Responder(string resposta) => _resposta = resposta;

    /// <summary>Faz a próxima resposta parar com erro depois do primeiro pedaço, como uma conexão que cai.</summary>
    public void FalharNoMeioDaProximaResposta() => Volatile.Write(ref _falharNoMeio, 1);

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Pedidos.Enqueue(messages.ToList());
        var falhar = Interlocked.Exchange(ref _falharNoMeio, 0) == 1;
        var resposta = _resposta;

        for (var inicio = 0; inicio < resposta.Length; inicio += LetrasPorPedaco)
        {
            if (falhar && inicio > 0)
            {
                throw new HttpRequestException("A API de IA caiu no meio da resposta (simulado no teste).");
            }

            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();

            yield return new ChatResponseUpdate(ChatRole.Assistant, resposta.Substring(inicio, Math.Min(LetrasPorPedaco, resposta.Length - inicio)));
        }
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("O DocChat só pede respostas em streaming.");

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
    }
}
