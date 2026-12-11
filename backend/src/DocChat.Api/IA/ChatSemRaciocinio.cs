using Microsoft.Extensions.AI;
using OpenAI.Chat;

namespace DocChat.Api.IA;

/// <summary>
/// Desliga o "raciocínio" do modelo de chat, mandando chat_template_kwargs.enable_thinking = false
/// em cada chamada.
/// </summary>
/// <remarks>
/// O Gemma 4 no Workers AI pensa antes de responder: a primeira palavra demorava de 7 a 11 segundos,
/// e os tokens do raciocínio (centenas por pergunta) contam na cota. Para responder a partir de
/// trechos dados, ele acerta igual sem pensar. O Microsoft.Extensions.AI não tem uma opção para
/// isso, então o campo vai direto no corpo da requisição do SDK da OpenAI.
/// </remarks>
public sealed class ChatSemRaciocinio(IChatClient interno) : DelegatingChatClient(interno)
{
    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<Microsoft.Extensions.AI.ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetResponseAsync(messages, SemRaciocinio(options), cancellationToken);

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<Microsoft.Extensions.AI.ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetStreamingResponseAsync(messages, SemRaciocinio(options), cancellationToken);

    private static ChatOptions SemRaciocinio(ChatOptions? options)
    {
        var ajustadas = options?.Clone() ?? new ChatOptions();
        ajustadas.RawRepresentationFactory ??= _ => OpcoesDaOpenAI();
        return ajustadas;
    }

    private static ChatCompletionOptions OpcoesDaOpenAI()
    {
        var opcoes = new ChatCompletionOptions();

        // Patch acrescenta campos que o SDK não conhece ao JSON da requisição. A API ainda está
        // marcada como experimental (SCME0001), mas é o caminho oficial do SDK para isso.
#pragma warning disable SCME0001
        opcoes.Patch.Set("$.chat_template_kwargs.enable_thinking"u8, false);
#pragma warning restore SCME0001

        return opcoes;
    }
}
