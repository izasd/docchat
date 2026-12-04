using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace DocChat.Tests.Pdf;

/// <summary>Gera PDFs pequenos para os testes, sem depender de arquivos guardados no repositório.</summary>
internal static class PdfDeTeste
{
    /// <summary>
    /// Um PDF com uma página para cada texto, uma linha do PDF para cada linha do texto. Texto
    /// vazio vira uma página sem texto nenhum, como a de um documento escaneado.
    /// </summary>
    /// <remarks>
    /// Use só texto sem acentos. O gerador do PdfPig grava as fontes padrão sem declarar a
    /// codificação, e na leitura os acentos voltam trocados ("á" vira "Æ"). PDFs de verdade
    /// declaram a codificação; os acentos são testados com Arquivos/contrato.pdf.
    /// </remarks>
    public static byte[] Criar(params string[] paginas)
    {
        var builder = new PdfDocumentBuilder();
        var fonte = builder.AddStandard14Font(Standard14Font.Helvetica);

        foreach (var texto in paginas)
        {
            var pagina = builder.AddPage(PageSize.A4);
            var altura = 800.0;

            foreach (var linha in texto.Split('\n'))
            {
                if (linha.Length > 0)
                {
                    pagina.AddText(linha, 12, new PdfPoint(50, altura), fonte);
                }

                altura -= 16;
            }
        }

        return builder.Build();
    }
}
