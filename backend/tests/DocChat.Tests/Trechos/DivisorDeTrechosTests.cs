using DocChat.Core.Trechos;
using DocChat.Infra.Pdf;

namespace DocChat.Tests.Trechos;

public class DivisorDeTrechosTests
{
    // Tamanhos pequenos para os exemplos caberem no teste: trechos de 5 a 8 palavras, com 2 de sobreposição.
    private static readonly OpcoesDeDivisao Pequenas = new(MinimoDePalavras: 5, MaximoDePalavras: 8, PalavrasDeSobreposicao: 2);

    [Fact]
    public void TextoDeUmaPaginaSo_ViraUmTrechoSo()
    {
        var trechos = DivisorDeTrechos.Dividir(["O prazo para recurso é de 30 dias.\nDepois disso, a decisão é final."]);

        var trecho = Assert.Single(trechos);
        Assert.Equal(new Trecho(Pagina: 1, Ordem: 0, "O prazo para recurso é de 30 dias.\nDepois disso, a decisão é final."), trecho);
    }

    [Fact]
    public void PaginaComOMaximoDePalavras_ViraUmTrechoSo()
    {
        var trechos = DivisorDeTrechos.Dividir([Palavras(1, 8)], Pequenas);

        Assert.Equal(Palavras(1, 8), Assert.Single(trechos).Conteudo);
    }

    [Fact]
    public void CadaTrecho_GuardaAPaginaDeOndeSaiu()
    {
        var trechos = DivisorDeTrechos.Dividir(["Capa do edital", "Item 1: inscrições", "Item 2: provas"]);

        Assert.Equal([(1, 0, "Capa do edital"), (2, 1, "Item 1: inscrições"), (3, 2, "Item 2: provas")],
            trechos.Select(t => (t.Pagina, t.Ordem, t.Conteudo)));
    }

    [Fact]
    public void PaginaLonga_TodosOsTrechosFicamNaPaginaDela()
    {
        var trechos = DivisorDeTrechos.Dividir(["Capa", Palavras(1, 20), "Fim"], Pequenas);

        Assert.Equal([1, 2, 2, 2, 3], trechos.Select(t => t.Pagina));
        Assert.Equal([0, 1, 2, 3, 4], trechos.Select(t => t.Ordem));
    }

    [Fact]
    public void PaginasSemTexto_NaoViramTrechos()
    {
        var trechos = DivisorDeTrechos.Dividir(["Introdução", "", " \n\t ", "Conclusão"]);

        Assert.Equal([1, 4], trechos.Select(t => t.Pagina));
        Assert.Equal([0, 1], trechos.Select(t => t.Ordem));
    }

    [Fact]
    public void DocumentoSemTexto_NaoTemTrechos()
    {
        Assert.Empty(DivisorDeTrechos.Dividir([]));
        Assert.Empty(DivisorDeTrechos.Dividir(["", "   "]));
    }

    [Fact]
    public void SemFimDeFraseNemDeParagrafo_CortaNoMaximoERepeteASobreposicao()
    {
        var trechos = DivisorDeTrechos.Dividir([Palavras(1, 20)], Pequenas);

        Assert.Equal([Palavras(1, 8), Palavras(7, 14), Palavras(13, 20)], trechos.Select(t => t.Conteudo));
    }

    [Fact]
    public void PrefereCortarNoFimDeUmParagrafo()
    {
        var texto = Palavras(1, 6) + "\n\n" + Palavras(7, 20);

        var trechos = DivisorDeTrechos.Dividir([texto], Pequenas);

        Assert.Equal(Palavras(1, 6), trechos[0].Conteudo);
        Assert.StartsWith("p5 p6\n\np7", trechos[1].Conteudo); // a sobreposição mantém a quebra de parágrafo
    }

    [Theory]
    [InlineData("p6.")]
    [InlineData("p6!")]
    [InlineData("p6?")]
    [InlineData("p6…")]
    [InlineData("p6.\"")]
    [InlineData("p6.)")]
    [InlineData("p6.”")]
    public void SemParagrafo_PrefereCortarNoFimDeUmaFrase(string fimDaFrase)
    {
        var texto = $"{Palavras(1, 5)} {fimDaFrase} {Palavras(7, 20)}";

        var trechos = DivisorDeTrechos.Dividir([texto], Pequenas);

        Assert.Equal($"{Palavras(1, 5)} {fimDaFrase}", trechos[0].Conteudo);
    }

    [Fact]
    public void FimDeParagrafo_TemPreferenciaSobreFimDeFrase()
    {
        // O parágrafo termina na palavra 5 e uma frase termina na 7: corta no parágrafo, mesmo sendo antes.
        var texto = $"{Palavras(1, 5)}\n\np6 p7. {Palavras(8, 20)}";

        var trechos = DivisorDeTrechos.Dividir([texto], Pequenas);

        Assert.Equal(Palavras(1, 5), trechos[0].Conteudo);
    }

    [Fact]
    public void NaoDeixaUmUltimoTrechoQuaseSoDeSobreposicao()
    {
        // Cortar no máximo (8) deixaria por último "p7 p8 p9", com 2 das 3 palavras repetidas.
        var trechos = DivisorDeTrechos.Dividir([Palavras(1, 9)], Pequenas);

        Assert.Equal([Palavras(1, 6), Palavras(5, 9)], trechos.Select(t => t.Conteudo));
    }

    [Fact]
    public void ComOsTamanhosPadrao_801PalavrasViramDoisTrechosEquilibrados()
    {
        var trechos = DivisorDeTrechos.Dividir([Palavras(1, 801)]);

        Assert.Equal([500, 401], trechos.Select(t => ContarPalavras(t.Conteudo)));
    }

    [Fact]
    public void ComOsTamanhosPadrao_PaginaLongaRespeitaOsLimitesASobreposicaoENaoPerdePalavras()
    {
        // Uma frase termina a cada 37 palavras, para o corte ter onde escolher.
        var palavras = Enumerable.Range(1, 2500).Select(i => i % 37 == 0 ? $"p{i}." : $"p{i}").ToArray();
        var opcoes = OpcoesDeDivisao.Padrao;

        var trechos = DivisorDeTrechos.Dividir([string.Join(' ', palavras)]);
        var palavrasDosTrechos = trechos.Select(t => t.Conteudo.Split(' ')).ToArray();

        Assert.True(palavrasDosTrechos.Length > 1);
        Assert.All(palavrasDosTrechos[..^1], p => Assert.InRange(p.Length, opcoes.MinimoDePalavras, opcoes.MaximoDePalavras));
        Assert.InRange(palavrasDosTrechos[^1].Length, 1, opcoes.MaximoDePalavras);

        // Fora o último, todos os trechos terminam num fim de frase.
        Assert.All(palavrasDosTrechos[..^1], p => Assert.EndsWith(".", p[^1]));

        for (var i = 1; i < palavrasDosTrechos.Length; i++)
        {
            var sobreposicao = opcoes.PalavrasDeSobreposicao;
            Assert.Equal(palavrasDosTrechos[i - 1][^sobreposicao..], palavrasDosTrechos[i][..sobreposicao]);
        }

        // Tirando a sobreposição, os trechos juntos são o texto inteiro, na ordem.
        var reconstruido = palavrasDosTrechos[0]
            .Concat(palavrasDosTrechos.Skip(1).SelectMany(p => p.Skip(opcoes.PalavrasDeSobreposicao)));
        Assert.Equal(palavras, reconstruido);
    }

    [Fact]
    public void ContratoDeVerdade_ViraUmTrechoPorPagina()
    {
        var pdf = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Pdf", "Arquivos", "contrato.pdf"));

        var trechos = DivisorDeTrechos.Dividir(LeitorDePdf.ExtrairTexto(pdf));

        Assert.Equal([1, 2, 3], trechos.Select(t => t.Pagina));
        Assert.StartsWith("Pagamento e multas\nCláusula 3ª", trechos[1].Conteudo);
    }

    [Theory]
    [InlineData(0, 8, 0)] // mínimo zero
    [InlineData(9, 8, 2)] // mínimo maior que o máximo
    [InlineData(5, 8, 5)] // sobreposição do tamanho do mínimo
    [InlineData(5, 8, -1)] // sobreposição negativa
    public void OpcoesInvalidas_SaoRecusadas(int minimo, int maximo, int sobreposicao)
    {
        var opcoes = new OpcoesDeDivisao(minimo, maximo, sobreposicao);

        Assert.Throws<ArgumentException>(() => DivisorDeTrechos.Dividir(["texto"], opcoes));
    }

    /// <summary>"p1 p2 p3 ..." de <paramref name="de"/> até <paramref name="ate"/>, para conferir onde cada trecho começa e termina.</summary>
    private static string Palavras(int de, int ate) =>
        string.Join(' ', Enumerable.Range(de, ate - de + 1).Select(i => $"p{i}"));

    private static int ContarPalavras(string texto) =>
        texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
