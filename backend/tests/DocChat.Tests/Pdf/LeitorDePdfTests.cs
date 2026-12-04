using System.Text;
using DocChat.Infra.Pdf;

namespace DocChat.Tests.Pdf;

public class LeitorDePdfTests
{
    [Fact]
    public void TentarAbrir_ContaAsPaginas()
    {
        var pdf = PdfDeTeste.Criar("Primeira", "Segunda", "Terceira");

        Assert.True(LeitorDePdf.TentarAbrir(pdf, out var totalPaginas, out var erro), erro);
        Assert.Equal(3, totalPaginas);
    }

    [Fact]
    public void TentarAbrir_RecusaArquivoQueNaoEPdfMesmoComExtensaoCerta()
    {
        var conteudo = "PK\u0003\u0004 isto é um .docx renomeado para .pdf"u8.ToArray();

        Assert.False(LeitorDePdf.TentarAbrir(conteudo, out _, out var erro));
        Assert.Equal("O arquivo não é um PDF.", erro);
    }

    [Fact]
    public void TentarAbrir_RecusaPdfCorrompido()
    {
        var conteudo = Encoding.ASCII.GetBytes("%PDF-1.7\nsó o cabeçalho, sem nenhum objeto do PDF");

        Assert.False(LeitorDePdf.TentarAbrir(conteudo, out _, out var erro));
        Assert.Equal("Não foi possível ler o PDF. O arquivo pode estar corrompido.", erro);
    }

    [Fact]
    public void ExtrairTexto_DevolveOTextoDeCadaPaginaNaOrdem()
    {
        var pdf = PdfDeTeste.Criar("Clausula 1: o prazo de entrega e de 30 dias.", "Clausula 2: a multa e de 2%.");

        var paginas = LeitorDePdf.ExtrairTexto(pdf);

        Assert.Equal(["Clausula 1: o prazo de entrega e de 30 dias.", "Clausula 2: a multa e de 2%."], paginas);
    }

    [Fact]
    public void ExtrairTexto_MantemAsQuebrasDeLinha()
    {
        var pdf = PdfDeTeste.Criar("Capitulo 1\nIntroducao ao contrato");

        var paginas = LeitorDePdf.ExtrairTexto(pdf);

        Assert.Equal("Capitulo 1\nIntroducao ao contrato", Assert.Single(paginas));
    }

    [Fact]
    public void ExtrairTexto_PaginaSemTextoViraTextoVazio()
    {
        var pdf = PdfDeTeste.Criar("Pagina com texto", "");

        var paginas = LeitorDePdf.ExtrairTexto(pdf);

        Assert.Equal(["Pagina com texto", ""], paginas);
    }

    [Fact]
    public void ExtrairTexto_PdfDeVerdade_MantemAcentosESimbolos()
    {
        // Contrato fictício de 3 páginas, impresso em PDF pelo navegador (fontes reais, com codificação declarada).
        var pdf = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Pdf", "Arquivos", "contrato.pdf"));

        var paginas = LeitorDePdf.ExtrairTexto(pdf);

        Assert.Equal(3, paginas.Count);
        Assert.StartsWith("Contrato de Prestação de Serviços\nCláusula 1ª — Do objeto.", paginas[0]);
        Assert.Contains("R$ 4.500,00 (quatro mil e quinhentos", paginas[1]);
        Assert.Contains("até o 5º dia útil", paginas[1]);
        Assert.StartsWith("Rescisão\n", paginas[2]);
    }
}
