namespace DocChat.Core.Documentos;

public static class RegrasDeDocumento
{
    public const long TamanhoMaximoEmBytes = 20 * 1024 * 1024;
    public const int TamanhoMaximoEmMegabytes = (int)(TamanhoMaximoEmBytes / (1024 * 1024));
    public const int MaximoDePaginas = 200;
    public const int TamanhoMaximoNomeArquivo = 255;
    public const string NomeArquivoPadrao = "documento.pdf";

    /// <summary>
    /// Uma página com menos letras e dígitos que isso conta como "sem texto". É o que sobra numa
    /// página escaneada que só tem o número da página ou um carimbo de texto.
    /// </summary>
    public const int MinimoDeCaracteresPorPagina = 20;

    public const string MensagemSemTexto =
        "Não encontramos texto neste PDF: ele parece ser escaneado (só imagens). " +
        "Envie uma versão com texto selecionável ou passe o arquivo por um programa de OCR antes.";

    public const string MensagemFalhaNaIA =
        "Não foi possível preparar este documento para a busca agora: o serviço de IA está fora do ar " +
        "ou a cota gratuita do dia acabou. Tente enviar o arquivo de novo mais tarde.";

    public const string MensagemFalhaInesperada =
        "Não foi possível processar este documento por um erro inesperado. Tente enviar o arquivo de novo.";

    /// <summary>
    /// Confere a assinatura do PDF ("%PDF-") no conteúdo, em vez de confiar na extensão ou no
    /// tipo informado pelo navegador. A especificação aceita lixo antes dela, até o byte 1024.
    /// </summary>
    public static bool PareceUmPdf(ReadOnlySpan<byte> conteudo)
    {
        var inicio = conteudo[..Math.Min(conteudo.Length, 1024)];

        return inicio.IndexOf("%PDF-"u8) >= 0;
    }

    /// <summary>
    /// Nome para mostrar na lista e nas citações: sem o caminho que alguns navegadores mandam,
    /// sem caracteres de controle e com no máximo <see cref="TamanhoMaximoNomeArquivo"/> caracteres
    /// (encurtando o nome, mas não a extensão).
    /// </summary>
    public static string NormalizarNomeArquivo(string? nome)
    {
        var semCaminho = (nome ?? string.Empty).Split('/', '\\')[^1];
        var limpo = string.Concat(semCaminho.Where(c => !char.IsControl(c))).Trim();

        if (limpo.Length == 0)
        {
            return NomeArquivoPadrao;
        }

        if (limpo.Length <= TamanhoMaximoNomeArquivo)
        {
            return limpo;
        }

        var extensao = Path.GetExtension(limpo);
        if (extensao.Length > 10)
        {
            extensao = string.Empty; // não é uma extensão de verdade, só um ponto no meio do nome
        }

        var corte = TamanhoMaximoNomeArquivo - extensao.Length;
        if (char.IsHighSurrogate(limpo[corte - 1]))
        {
            corte--; // não separa as duas metades de um emoji
        }

        return limpo[..corte].TrimEnd() + extensao;
    }

    public static bool TemTexto(string textoDaPagina)
    {
        var caracteres = 0;
        foreach (var c in textoDaPagina)
        {
            if (char.IsLetterOrDigit(c) && ++caracteres >= MinimoDeCaracteresPorPagina)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Verdadeiro quando nenhuma página tem texto: o PDF é só imagem, como um documento escaneado.</summary>
    public static bool NenhumaPaginaComTexto(IEnumerable<string> paginas) => !paginas.Any(TemTexto);
}
