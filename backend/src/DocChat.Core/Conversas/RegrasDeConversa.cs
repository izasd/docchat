namespace DocChat.Core.Conversas;

public static class RegrasDeConversa
{
    public const int TamanhoMaximoDaPergunta = 1000;
    public const int TamanhoMaximoDoTitulo = 80;
    public const int MaximoDeDocumentos = 50;
    public const string TituloPadrao = "Nova conversa";

    /// <summary>A frase que o prompt pede quando os trechos não trazem a resposta.</summary>
    public const string RespostaSemInformacao = "Não encontrei essa informação nos documentos.";

    public const string MensagemSemDocumentos =
        "Ainda não há documentos prontos para consulta nesta conversa. " +
        "Envie um PDF e espere o processamento terminar.";

    public const string MensagemFalhaNaIA =
        "Não foi possível responder agora: o serviço de IA está fora do ar ou a cota gratuita do dia " +
        "acabou. Tente de novo mais tarde.";

    /// <summary>A pergunta sem espaços nas pontas, ou null se ela estiver vazia.</summary>
    public static string? NormalizarPergunta(string? pergunta)
    {
        var normalizada = pergunta?.Trim();
        return string.IsNullOrEmpty(normalizada) ? null : normalizada;
    }

    /// <summary>
    /// O título da conversa: a primeira pergunta numa linha só, encurtada numa palavra inteira (com
    /// reticências) quando passa de <see cref="TamanhoMaximoDoTitulo"/> caracteres.
    /// </summary>
    public static string GerarTitulo(string pergunta)
    {
        var umaLinha = string.Join(' ', pergunta.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        if (umaLinha.Length == 0)
        {
            return TituloPadrao;
        }

        if (umaLinha.Length <= TamanhoMaximoDoTitulo)
        {
            return umaLinha;
        }

        // Até TamanhoMaximoDoTitulo - 1 caracteres, para caber a reticência.
        var limite = TamanhoMaximoDoTitulo - 1;
        var espaco = umaLinha.LastIndexOf(' ', limite);
        var tamanho = espaco > 0 ? espaco : limite;

        // Sem palavra inteira para cortar: não separa as duas metades de um emoji.
        if (espaco <= 0 && char.IsHighSurrogate(umaLinha[tamanho - 1]))
        {
            tamanho--;
        }

        return umaLinha[..tamanho].TrimEnd(' ', ',', ';', ':', '-') + "…";
    }
}
