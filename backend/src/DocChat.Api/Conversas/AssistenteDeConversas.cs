using System.Runtime.CompilerServices;
using System.Text;
using DocChat.Api.IA;
using DocChat.Core.Conversas;
using DocChat.Infra.Busca;
using DocChat.Infra.Dados;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace DocChat.Api.Conversas;

/// <summary>O que acontece durante uma resposta, na ordem em que a pessoa recebe.</summary>
public abstract record EventoDaResposta;

/// <summary>Um pedaço do texto da resposta, assim que o modelo o gera.</summary>
public sealed record PedacoDaResposta(string Texto) : EventoDaResposta;

/// <summary>A resposta terminou e foi gravada, com as fontes citadas.</summary>
public sealed record RespostaConcluida(MensagemResponse Mensagem) : EventoDaResposta;

/// <summary>A resposta não pôde ser concluída. Nada é gravado, e a pessoa pode perguntar de novo.</summary>
public sealed record FalhaNaResposta(string Mensagem) : EventoDaResposta;

/// <summary>
/// Responde uma pergunta da conversa: busca os trechos, monta o prompt, repassa a resposta do
/// modelo enquanto ela é gerada e, no fim, grava a pergunta e a resposta com as fontes citadas.
/// </summary>
public class AssistenteDeConversas(
    AppDbContext db,
    BuscaDeTrechos busca,
    IChatClient chat,
    IOptions<OpcoesDeIA> opcoes,
    TimeProvider relogio,
    ILogger<AssistenteDeConversas> logger)
{
    public async IAsyncEnumerable<EventoDaResposta> ResponderAsync(
        Conversation conversa, string pergunta, [EnumeratorCancellation] CancellationToken ct = default)
    {
        var perguntadaEm = relogio.GetUtcNow().UtcDateTime;
        var historico = await LerHistoricoAsync(conversa.Id, ct);

        var trechos = await BuscarTrechosAsync(conversa, MontadorDePrompt.TextoDaBusca(historico, pergunta), ct);
        if (trechos is null)
        {
            yield return new FalhaNaResposta(RegrasDeConversa.MensagemFalhaNaIA);
            yield break;
        }

        var resposta = new StringBuilder();

        if (trechos.Count == 0)
        {
            // A rota confere antes que há trechos; isto só acontece se os documentos foram apagados
            // nesse meio-tempo, e aí não há o que perguntar ao modelo.
            resposta.Append(RegrasDeConversa.RespostaSemInformacao);
            yield return new PedacoDaResposta(RegrasDeConversa.RespostaSemInformacao);
        }
        else
        {
            var prompt = MontadorDePrompt.Montar(
                trechos.Select(t => new TrechoDoPrompt(t.NomeArquivo, t.Pagina, t.Conteudo)).ToList(), historico, pergunta);

            // Temperatura baixa: a resposta deve sair dos trechos, não da criatividade do modelo.
            var opcoesDoChat = new ChatOptions { Temperature = 0.2f, MaxOutputTokens = opcoes.Value.MaximoDeTokensNaResposta };

            await using var partes = chat.GetStreamingResponseAsync(ParaMensagens(prompt), opcoesDoChat, ct).GetAsyncEnumerator(ct);

            while (true)
            {
                // Um "yield return" não pode ficar dentro de try/catch, então a parte que pode
                // falhar (pedir o próximo pedaço) fica num método separado.
                var (temPedaco, falhou) = await AvancarAsync(partes, conversa.Id, ct);

                if (falhou)
                {
                    yield return new FalhaNaResposta(RegrasDeConversa.MensagemFalhaNaIA);
                    yield break;
                }

                if (!temPedaco)
                {
                    break;
                }

                var texto = partes.Current.Text;
                if (texto.Length > 0)
                {
                    resposta.Append(texto);
                    yield return new PedacoDaResposta(texto);
                }
            }

            if (string.IsNullOrWhiteSpace(resposta.ToString()))
            {
                logger.LogWarning("O modelo terminou sem resposta na conversa {ConversaId}.", conversa.Id);
                yield return new FalhaNaResposta(RegrasDeConversa.MensagemFalhaNaIA);
                yield break;
            }
        }

        var mensagem = await GravarAsync(conversa, pergunta, perguntadaEm, resposta.ToString().Trim(), trechos);
        yield return new RespostaConcluida(MensagemResponse.De(mensagem));
    }

    /// <summary>As últimas mensagens da conversa, da mais antiga para a mais recente.</summary>
    private async Task<List<MensagemDoHistorico>> LerHistoricoAsync(Guid conversaId, CancellationToken ct)
    {
        var ultimas = await db.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversaId)
            .OrderByDescending(m => m.CriadoEm)
            .ThenByDescending(m => m.Id)
            .Take(opcoes.Value.MensagensDeHistorico)
            .Select(m => new MensagemDoHistorico(m.Papel, m.Conteudo))
            .ToListAsync(ct);

        ultimas.Reverse();
        return ultimas;
    }

    /// <summary>Os trechos mais parecidos com a pergunta, ou null se a IA (embeddings) falhar.</summary>
    private async Task<IReadOnlyList<TrechoEncontrado>?> BuscarTrechosAsync(Conversation conversa, string texto, CancellationToken ct)
    {
        try
        {
            var documentos = conversa.DocumentoIds.Count > 0 ? conversa.DocumentoIds : null;
            return await busca.BuscarAsync(conversa.UserId, texto, opcoes.Value.TrechosPorBusca, documentos, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Falha ao buscar os trechos para a conversa {ConversaId}.", conversa.Id);
            return null;
        }
    }

    private async Task<(bool TemPedaco, bool Falhou)> AvancarAsync(
        IAsyncEnumerator<ChatResponseUpdate> partes, Guid conversaId, CancellationToken ct)
    {
        try
        {
            return (await partes.MoveNextAsync(), false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Falha ao gerar a resposta na conversa {ConversaId}.", conversaId);
            return (false, true);
        }
    }

    private async Task<Message> GravarAsync(
        Conversation conversa, string pergunta, DateTime perguntadaEm, string resposta, IReadOnlyList<TrechoEncontrado> trechos)
    {
        var fontes = Citacoes.Extrair(resposta, trechos.Count)
            .Select(numero =>
            {
                var trecho = trechos[numero - 1];
                return new Fonte { Numero = numero, DocumentoId = trecho.DocumentoId, NomeArquivo = trecho.NomeArquivo, Pagina = trecho.Pagina };
            })
            .ToList();

        // A resposta inteira já foi gerada e enviada: grava mesmo se a pessoa fechar a página
        // agora, para ela aparecer no histórico.
        var semCancelar = CancellationToken.None;

        if (!await db.Messages.AnyAsync(m => m.ConversationId == conversa.Id, semCancelar))
        {
            conversa.Titulo = RegrasDeConversa.GerarTitulo(pergunta);
        }

        var daPessoa = new Message
        {
            ConversationId = conversa.Id,
            Papel = PapelDaMensagem.Usuario,
            Conteudo = pergunta,
            CriadoEm = perguntadaEm,
        };

        var doAssistente = new Message
        {
            ConversationId = conversa.Id,
            Papel = PapelDaMensagem.Assistente,
            Conteudo = resposta,
            Fontes = fontes,
            CriadoEm = relogio.GetUtcNow().UtcDateTime,
        };

        db.Messages.AddRange(daPessoa, doAssistente);
        await db.SaveChangesAsync(semCancelar);

        return doAssistente;
    }

    private static List<ChatMessage> ParaMensagens(Prompt prompt)
    {
        List<ChatMessage> mensagens = [new(ChatRole.System, prompt.Sistema)];

        mensagens.AddRange(prompt.Historico.Select(m => new ChatMessage(
            m.Papel == PapelDaMensagem.Usuario ? ChatRole.User : ChatRole.Assistant, m.Conteudo)));

        mensagens.Add(new(ChatRole.User, prompt.Pergunta));
        return mensagens;
    }
}
