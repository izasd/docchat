using System.Net;
using System.Net.Http.Json;
using DocChat.Api.Conversas;
using DocChat.Core.Conversas;
using DocChat.IntegrationTests.Infraestrutura;
using Microsoft.Extensions.AI;

namespace DocChat.IntegrationTests;

[Collection(ColecaoDaApi.Nome)]
public class ConversasTests(ApiFactory api)
{
    private const string PaginaDoPrazo = "Clausula primeira. O contrato vale por doze meses a partir da assinatura.";
    private const string PaginaDaMulta = "Clausula quarta. O atraso no pagamento implica multa de dois por cento.";

    [Fact]
    public async Task Pergunta_RespondeAosPoucosEGravaComAsFontesCitadas()
    {
        var ana = await api.CriarPessoaAsync();
        var contrato = await ana.EnviarPdfProntoAsync("contrato.pdf", PaginaDoPrazo, PaginaDaMulta);
        var conversa = await ana.CriarConversaAsync();
        api.Chat.Responder("A multa por atraso e de dois por cento [1].");

        var resposta = await ana.PerguntarAsync(conversa.Id, "Qual a multa por atraso no pagamento?");

        // O texto chega em vários eventos, e o evento "fim" traz a mensagem gravada com as fontes.
        Assert.True(resposta.Eventos.Count(e => e.EventType == "texto") > 1);
        Assert.Equal("A multa por atraso e de dois por cento [1].", resposta.Texto);
        Assert.Equal([new FonteResponse(1, contrato.Id, "contrato.pdf", 2)], resposta.Fim!.Fontes);

        // No prompt, o trecho [1] é a página da multa, a mais parecida com a pergunta.
        var prompt = api.Chat.Pedidos.Last();
        Assert.Equal(ChatRole.System, prompt[0].Role);
        Assert.Contains($"[1] (contrato.pdf, página 2)\n{PaginaDaMulta}", prompt[^1].Text);
        Assert.EndsWith("Pergunta: Qual a multa por atraso no pagamento?", prompt[^1].Text);

        var gravada = await ana.ObterConversaAsync(conversa.Id);
        Assert.Equal("Qual a multa por atraso no pagamento?", gravada.Titulo);
        Assert.Equal([PapelDaMensagem.Usuario, PapelDaMensagem.Assistente], gravada.Mensagens.Select(m => m.Papel));
        Assert.Equal(["Qual a multa por atraso no pagamento?", resposta.Texto], gravada.Mensagens.Select(m => m.Conteudo));
        Assert.Equal(resposta.Fim.Fontes, gravada.Mensagens[1].Fontes);
    }

    [Fact]
    public async Task PerguntaDeContinuacao_LevaAsMensagensAnterioresEOAssuntoParaABusca()
    {
        var ana = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("contrato.pdf", PaginaDoPrazo, PaginaDaMulta);
        var conversa = await ana.CriarConversaAsync();

        api.Chat.Responder("A multa e de dois por cento [1].");
        await ana.PerguntarAsync(conversa.Id, "Qual a multa por atraso?");
        api.Chat.Responder("Os juros sao de um por cento ao mes [2].");
        await ana.PerguntarAsync(conversa.Id, "E os juros?");

        // A resposta anterior volta sem a citação: o [1] dela era de outra lista de trechos.
        var prompt = api.Chat.Pedidos.Last();
        Assert.Equal([ChatRole.System, ChatRole.User, ChatRole.Assistant, ChatRole.User], prompt.Select(m => m.Role));
        Assert.Equal("Qual a multa por atraso?", prompt[1].Text);
        Assert.Equal("A multa e de dois por cento.", prompt[2].Text);
        Assert.EndsWith("Pergunta: E os juros?", prompt[3].Text);

        // "E os juros?" sozinha não diz de quê; a busca leva junto a pergunta anterior.
        Assert.Equal("Qual a multa por atraso?\nE os juros?", api.Embeddings.Textos.Last());

        var gravada = await ana.ObterConversaAsync(conversa.Id);
        Assert.Equal(4, gravada.Mensagens.Count);
        Assert.Equal("Qual a multa por atraso?", gravada.Titulo);
    }

    [Fact]
    public async Task ConversaLimitadaADocumentos_SoUsaOsTrechosDeles()
    {
        var ana = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("contrato.pdf", "O atraso no pagamento do contrato implica multa de dois por cento.");
        var edital = await ana.EnviarPdfProntoAsync("edital.pdf", "A inscricao paga fora do prazo tem multa de dez reais.");
        var conversa = await ana.CriarConversaAsync(edital.Id);

        await ana.PerguntarAsync(conversa.Id, "Qual a multa por atraso no pagamento do contrato?");

        var trechos = api.Chat.Pedidos.Last()[^1].Text;
        Assert.Contains("[1] (edital.pdf, página 1)", trechos);
        Assert.DoesNotContain("contrato.pdf", trechos);
    }

    [Fact]
    public async Task RespostaQueCitaTrechoInexistente_GravaSemEssaFonte()
    {
        var ana = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("contrato.pdf", PaginaDaMulta);
        var conversa = await ana.CriarConversaAsync();
        api.Chat.Responder("A multa e de dois por cento [1]. Os juros sao de um por cento [7].");

        var resposta = await ana.PerguntarAsync(conversa.Id, "Qual a multa?");

        Assert.Equal([1], resposta.Fim!.Fontes.Select(f => f.Numero));
    }

    [Fact]
    public async Task SemDocumentosProntos_Responde409SemChamarAIA()
    {
        var ana = await api.CriarPessoaAsync();
        var conversa = await ana.CriarConversaAsync();
        var chamadasAntes = api.Chat.Pedidos.Count;

        var problema = await ClienteDaApi.LerProblemaAsync(
            await ana.EnviarPerguntaAsync(conversa.Id, "Qual a multa?"), HttpStatusCode.Conflict);

        Assert.Equal(RegrasDeConversa.MensagemSemDocumentos, problema.Detail);
        Assert.Equal(chamadasAntes, api.Chat.Pedidos.Count);
    }

    [Fact]
    public async Task QuandoAIAFalhaNoMeio_MandaEventoDeErroENaoGravaNada()
    {
        var ana = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("contrato.pdf", PaginaDaMulta);
        var conversa = await ana.CriarConversaAsync();
        api.Chat.FalharNoMeioDaProximaResposta();

        var resposta = await ana.PerguntarAsync(conversa.Id, "Qual a multa?");

        Assert.NotEmpty(resposta.Texto);
        Assert.Equal(RegrasDeConversa.MensagemFalhaNaIA, resposta.Erro);
        Assert.Null(resposta.Fim);

        var gravada = await ana.ObterConversaAsync(conversa.Id);
        Assert.Empty(gravada.Mensagens);
        Assert.Equal(RegrasDeConversa.TituloPadrao, gravada.Titulo);
    }

    [Fact]
    public async Task QuandoABuscaFalha_MandaEventoDeErroSemChamarOModelo()
    {
        var ana = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("contrato.pdf", PaginaDaMulta);
        var conversa = await ana.CriarConversaAsync();
        var chamadasAntes = api.Chat.Pedidos.Count;
        api.Embeddings.FalharNasProximasChamadas();

        var resposta = await ana.PerguntarAsync(conversa.Id, "Qual a multa?");

        Assert.Equal(RegrasDeConversa.MensagemFalhaNaIA, resposta.Erro);
        Assert.Equal(chamadasAntes, api.Chat.Pedidos.Count);
        Assert.Empty((await ana.ObterConversaAsync(conversa.Id)).Mensagens);
    }

    [Fact]
    public async Task Criar_ComDocumentoDeOutraPessoa_Recusa()
    {
        var ana = await api.CriarPessoaAsync();
        var bruno = await api.CriarPessoaAsync();
        var doBruno = await bruno.EnviarPdfProntoAsync("contrato.pdf", PaginaDaMulta);

        var problema = await ClienteDaApi.LerProblemaAsync(
            await ana.Cliente.PostAsJsonAsync("/api/conversas", new { documentos = new[] { doBruno.Id } }), HttpStatusCode.BadRequest);

        Assert.Contains("documentos", problema.Errors.Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task PerguntaVazia_Responde400(string pergunta)
    {
        var ana = await api.CriarPessoaAsync();
        var conversa = await ana.CriarConversaAsync();

        var problema = await ClienteDaApi.LerProblemaAsync(
            await ana.EnviarPerguntaAsync(conversa.Id, pergunta), HttpStatusCode.BadRequest);

        Assert.Contains("pergunta", problema.Errors.Keys);
    }

    [Fact]
    public async Task ConversaDeOutraPessoa_RespondeComoSeNaoExistisse()
    {
        var ana = await api.CriarPessoaAsync();
        var bruno = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("contrato.pdf", PaginaDaMulta);
        await bruno.EnviarPdfProntoAsync("contrato.pdf", PaginaDaMulta);
        var conversa = await ana.CriarConversaAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await bruno.Cliente.GetAsync($"/api/conversas/{conversa.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bruno.EnviarPerguntaAsync(conversa.Id, "Qual a multa?")).StatusCode);
        Assert.Empty(await ClienteDaApi.LerAsync<List<ConversaResponse>>(await bruno.Cliente.GetAsync("/api/conversas"), HttpStatusCode.OK));

        // E continua lá para a dona.
        Assert.Equal([conversa.Id], (await ClienteDaApi.LerAsync<List<ConversaResponse>>(
            await ana.Cliente.GetAsync("/api/conversas"), HttpStatusCode.OK)).Select(c => c.Id));
    }
}
