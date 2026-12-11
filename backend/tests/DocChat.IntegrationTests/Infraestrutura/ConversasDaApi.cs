using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text.Json;
using DocChat.Api.Conversas;

namespace DocChat.IntegrationTests.Infraestrutura;

/// <summary>Os eventos de uma resposta em streaming (Server-Sent Events), na ordem em que chegaram.</summary>
public record RespostaEmStreaming(IReadOnlyList<SseItem<string>> Eventos)
{
    /// <summary>O texto da resposta, juntando os pedaços dos eventos "texto".</summary>
    public string Texto => string.Concat(Dados<PedacoDaResposta>("texto").Select(p => p.Texto));

    /// <summary>A mensagem gravada, do evento "fim"; null se a resposta não terminou.</summary>
    public MensagemResponse? Fim => Dados<MensagemResponse>("fim").SingleOrDefault();

    /// <summary>A mensagem do evento "erro"; null se não houve erro.</summary>
    public string? Erro => Dados<FalhaNaResposta>("erro").SingleOrDefault()?.Mensagem;

    private IEnumerable<T> Dados<T>(string tipo) => Eventos
        .Where(e => e.EventType == tipo)
        .Select(e => JsonSerializer.Deserialize<T>(e.Data, ClienteDaApi.Json)!);
}

/// <summary>Atalhos para as rotas de conversas.</summary>
internal static class ConversasDaApi
{
    public static async Task<ConversaResponse> CriarConversaAsync(this Pessoa pessoa, params Guid[] documentos) =>
        await ClienteDaApi.LerAsync<ConversaResponse>(
            await pessoa.Cliente.PostAsJsonAsync("/api/conversas", new { documentos }), HttpStatusCode.Created);

    public static async Task<ConversaComMensagensResponse> ObterConversaAsync(this Pessoa pessoa, Guid conversaId) =>
        await ClienteDaApi.LerAsync<ConversaComMensagensResponse>(
            await pessoa.Cliente.GetAsync($"/api/conversas/{conversaId}"), HttpStatusCode.OK);

    public static Task<HttpResponseMessage> EnviarPerguntaAsync(this Pessoa pessoa, Guid conversaId, string pergunta) =>
        pessoa.Cliente.PostAsJsonAsync($"/api/conversas/{conversaId}/mensagens", new { pergunta });

    /// <summary>Faz a pergunta e lê a resposta em streaming até o fim.</summary>
    public static async Task<RespostaEmStreaming> PerguntarAsync(this Pessoa pessoa, Guid conversaId, string pergunta)
    {
        var resposta = await pessoa.EnviarPerguntaAsync(conversaId, pergunta);

        if (resposta.StatusCode != HttpStatusCode.OK)
        {
            Assert.Fail($"Esperava 200, mas a API respondeu {(int)resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        }

        Assert.Equal("text/event-stream", resposta.Content.Headers.ContentType?.MediaType);

        var eventos = new List<SseItem<string>>();
        await using var corpo = await resposta.Content.ReadAsStreamAsync();

        await foreach (var evento in SseParser.Create(corpo).EnumerateAsync())
        {
            eventos.Add(evento);
        }

        return new RespostaEmStreaming(eventos);
    }
}
