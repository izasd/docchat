using DocChat.Core.Conversas;

namespace DocChat.Tests.Conversas;

public class RegrasDeConversaTests
{
    [Theory]
    [InlineData("  Qual é a multa?  ", "Qual é a multa?")]
    [InlineData("Qual é a multa?\n", "Qual é a multa?")]
    public void NormalizarPergunta_TiraOsEspacosDasPontas(string pergunta, string esperado)
    {
        Assert.Equal(esperado, RegrasDeConversa.NormalizarPergunta(pergunta));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n\t ")]
    public void NormalizarPergunta_Vazia_DevolveNull(string? pergunta)
    {
        Assert.Null(RegrasDeConversa.NormalizarPergunta(pergunta));
    }

    [Fact]
    public void GerarTitulo_PerguntaCurta_FicaInteiraNumaLinhaSo()
    {
        Assert.Equal("Qual é a multa por atraso?", RegrasDeConversa.GerarTitulo("Qual é a multa\n  por atraso?"));
    }

    [Fact]
    public void GerarTitulo_PerguntaLonga_CortaNumaPalavraInteiraComReticencias()
    {
        var pergunta = "Quais são as condições para rescindir o contrato de prestação de serviços antes do fim do prazo de vigência?";

        var titulo = RegrasDeConversa.GerarTitulo(pergunta);

        Assert.Equal("Quais são as condições para rescindir o contrato de prestação de serviços antes…", titulo);
        Assert.True(titulo.Length <= RegrasDeConversa.TamanhoMaximoDoTitulo);
    }

    [Fact]
    public void GerarTitulo_SemEspacos_CortaNoLimiteSemQuebrarEmoji()
    {
        var pergunta = new string('a', RegrasDeConversa.TamanhoMaximoDoTitulo - 2) + "😀😀";

        var titulo = RegrasDeConversa.GerarTitulo(pergunta);

        Assert.Equal(new string('a', RegrasDeConversa.TamanhoMaximoDoTitulo - 2) + "…", titulo);
    }
}
