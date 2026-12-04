using System.Text;
using DocChat.Core.Documentos;

namespace DocChat.Tests.Documentos;

public class RegrasDeDocumentoTests
{
    [Theory]
    [InlineData("%PDF-1.7\n...")]
    [InlineData("%PDF-2.0")]
    [InlineData("lixo antes da assinatura, que a especificação permite %PDF-1.4")]
    public void PareceUmPdf_AceitaAAssinaturaDoPdf(string inicio)
    {
        Assert.True(RegrasDeDocumento.PareceUmPdf(Encoding.ASCII.GetBytes(inicio)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("PK\u0003\u0004")] // .docx, .zip
    [InlineData("\u0089PNG")]
    [InlineData("%PDF")] // assinatura incompleta
    public void PareceUmPdf_RecusaOutrosConteudos(string inicio)
    {
        Assert.False(RegrasDeDocumento.PareceUmPdf(Encoding.Latin1.GetBytes(inicio)));
    }

    [Fact]
    public void PareceUmPdf_RecusaAssinaturaDepoisDoByte1024()
    {
        var conteudo = Encoding.ASCII.GetBytes(new string(' ', 1024) + "%PDF-1.7");

        Assert.False(RegrasDeDocumento.PareceUmPdf(conteudo));
    }

    [Theory]
    [InlineData("contrato.pdf", "contrato.pdf")]
    [InlineData("  edital 2026.pdf  ", "edital 2026.pdf")]
    [InlineData(@"C:\Users\ana\Downloads\manual.pdf", "manual.pdf")]
    [InlineData("/home/ana/manual.pdf", "manual.pdf")]
    [InlineData("nome\u0000com\u001Fcontrole.pdf", "nomecomcontrole.pdf")]
    public void NormalizarNomeArquivo_TiraCaminhoEspacosECaracteresDeControle(string nome, string esperado)
    {
        Assert.Equal(esperado, RegrasDeDocumento.NormalizarNomeArquivo(nome));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("pasta/")]
    public void NormalizarNomeArquivo_SemNomeUsaONomePadrao(string? nome)
    {
        Assert.Equal(RegrasDeDocumento.NomeArquivoPadrao, RegrasDeDocumento.NormalizarNomeArquivo(nome));
    }

    [Fact]
    public void NormalizarNomeArquivo_EncurtaNomeLongoSemPerderAExtensao()
    {
        var nome = new string('a', 300) + ".pdf";

        var normalizado = RegrasDeDocumento.NormalizarNomeArquivo(nome);

        Assert.Equal(RegrasDeDocumento.TamanhoMaximoNomeArquivo, normalizado.Length);
        Assert.EndsWith("a.pdf", normalizado);
    }

    [Fact]
    public void NormalizarNomeArquivo_NaoCortaUmEmojiAoMeio()
    {
        // O corte cairia entre as duas metades do emoji (um par de surrogates em UTF-16).
        var nome = new string('a', RegrasDeDocumento.TamanhoMaximoNomeArquivo - 5) + "😀" + "bbbb.pdf";

        var normalizado = RegrasDeDocumento.NormalizarNomeArquivo(nome);

        Assert.False(char.IsHighSurrogate(normalizado[^5]));
        Assert.EndsWith(".pdf", normalizado);
    }

    [Fact]
    public void NenhumaPaginaComTexto_PaginasVaziasOuSoComNumeroDePagina()
    {
        Assert.True(RegrasDeDocumento.NenhumaPaginaComTexto(["", "Página 2 de 3", "  3  "]));
    }

    [Fact]
    public void NenhumaPaginaComTexto_DocumentoSemPaginas()
    {
        Assert.True(RegrasDeDocumento.NenhumaPaginaComTexto([]));
    }

    [Fact]
    public void NenhumaPaginaComTexto_BastaUmaPaginaComTexto()
    {
        Assert.False(RegrasDeDocumento.NenhumaPaginaComTexto(["", "O prazo para recurso é de 30 dias corridos.", ""]));
    }
}
