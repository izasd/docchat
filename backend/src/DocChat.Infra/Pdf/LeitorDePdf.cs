using System.Diagnostics.CodeAnalysis;
using DocChat.Core.Documentos;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace DocChat.Infra.Pdf;

/// <summary>Lê PDFs com o PdfPig.</summary>
public static class LeitorDePdf
{
    private static readonly ParsingOptions Opcoes = new()
    {
        // Um PDF com uma fonte faltando perde só as letras dessa fonte, em vez de falhar inteiro.
        SkipMissingFonts = true,
    };

    /// <summary>
    /// Confere se o conteúdo é um PDF que dá para abrir e conta as páginas. Quando não é, devolve
    /// em <paramref name="erro"/> o motivo, escrito para quem enviou o arquivo.
    /// </summary>
    public static bool TentarAbrir(byte[] conteudo, out int totalPaginas, [NotNullWhen(false)] out string? erro)
    {
        totalPaginas = 0;

        if (!RegrasDeDocumento.PareceUmPdf(conteudo))
        {
            erro = "O arquivo não é um PDF.";
            return false;
        }

        try
        {
            using var documento = PdfDocument.Open(conteudo, Opcoes);
            totalPaginas = documento.NumberOfPages;
        }
        catch (PdfDocumentEncryptedException)
        {
            erro = "O PDF está protegido por senha. Envie uma versão sem senha.";
            return false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // O PdfPig lança exceções de vários tipos para arquivos quebrados; para quem enviou,
            // todas querem dizer a mesma coisa.
            erro = "Não foi possível ler o PDF. O arquivo pode estar corrompido.";
            return false;
        }

        if (totalPaginas == 0)
        {
            erro = "O PDF não tem páginas.";
            return false;
        }

        erro = null;
        return true;
    }

    /// <summary>
    /// O texto de cada página, na ordem (o item 0 é a página 1), já normalizado. Uma página que
    /// não dá para ler fica com texto vazio, sem impedir a leitura das outras.
    /// </summary>
    public static IReadOnlyList<string> ExtrairTexto(byte[] conteudo)
    {
        using var documento = PdfDocument.Open(conteudo, Opcoes);

        var paginas = new List<string>(documento.NumberOfPages);
        for (var numero = 1; numero <= documento.NumberOfPages; numero++)
        {
            paginas.Add(ExtrairTextoDaPagina(documento, numero));
        }

        return paginas;
    }

    private static string ExtrairTextoDaPagina(PdfDocument documento, int numero)
    {
        try
        {
            // Monta o texto na ordem em que ele aparece no conteúdo da página, com quebras de linha.
            return NormalizadorDeTexto.Normalizar(ContentOrderTextExtractor.GetText(documento.GetPage(numero)));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return string.Empty;
        }
    }
}
