using System.ComponentModel.DataAnnotations;

namespace DocChat.Api.IA;

/// <summary>Configuração da seção "IA", validada quando a aplicação inicia.</summary>
/// <remarks>
/// Funciona com qualquer API compatível com a da OpenAI. O padrão é o Cloudflare Workers AI, que
/// tem uma cota grátis diária. Em desenvolvimento, UrlBase e ChaveDeApi ficam nos user secrets;
/// em produção, nas variáveis de ambiente IA__UrlBase e IA__ChaveDeApi. Nunca em arquivo versionado.
/// </remarks>
public class OpcoesDeIA
{
    public const string Secao = "IA";

    /// <summary>Ex.: https://api.cloudflare.com/client/v4/accounts/{account_id}/ai/v1</summary>
    [Required, Url]
    public string UrlBase { get; set; } = string.Empty;

    [Required]
    public string ChaveDeApi { get; set; } = string.Empty;

    /// <summary>Precisa gerar vetores do tamanho da coluna do banco (ver Chunk.DimensoesDoEmbedding).</summary>
    [Required]
    public string ModeloDeEmbeddings { get; set; } = string.Empty;

    /// <summary>Trechos por chamada de embeddings. No Cloudflare, lotes de 100 trechos longos falham.</summary>
    [Range(1, 64)]
    public int TamanhoDoLote { get; set; } = 32;

    /// <summary>Quantos trechos a busca devolve para cada pergunta.</summary>
    [Range(1, 20)]
    public int TrechosPorBusca { get; set; } = 6;

    /// <summary>
    /// O modelo que escreve as respostas. Os modelos Llama do Workers AI não servem: no streaming
    /// eles mandam os números como número em JSON ("content": 2) em vez de texto, e o SDK da OpenAI
    /// descarta esses pedaços ("multa de 2%" chega como "multa de %"). Testado em dezembro de 2026.
    /// </summary>
    [Required]
    public string ModeloDeChat { get; set; } = string.Empty;

    /// <summary>Limite de tamanho da resposta, que também limita o gasto da cota por pergunta.</summary>
    [Range(100, 4096)]
    public int MaximoDeTokensNaResposta { get; set; } = 1024;

    /// <summary>Quantas mensagens anteriores da conversa vão no prompt, para perguntas de continuação.</summary>
    [Range(0, 20)]
    public int MensagensDeHistorico { get; set; } = 6;
}
