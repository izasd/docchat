using DocChat.Core.Conversas;

namespace DocChat.Tests.Conversas;

public class CitacoesTests
{
    [Fact]
    public void Extrair_DevolveOsNumerosNaOrdemEmQueAparecemSemRepetir()
    {
        var resposta = "A multa é de 2% [3]. O prazo é de 30 dias [1]. A multa vale para todo atraso [3].";

        Assert.Equal([3, 1], Citacoes.Extrair(resposta, totalDeTrechos: 6));
    }

    [Theory]
    [InlineData("Vale para os dois casos [1, 2].")]
    [InlineData("Vale para os dois casos [1,2].")]
    [InlineData("Vale para os dois casos [ 1 , 2 ].")]
    [InlineData("Vale para os dois casos [1][2].")]
    public void Extrair_EntendeVariasCitacoesJuntas(string resposta)
    {
        Assert.Equal([1, 2], Citacoes.Extrair(resposta, totalDeTrechos: 6));
    }

    [Fact]
    public void Extrair_IgnoraNumerosForaDosTrechosEnviados()
    {
        var resposta = "Uma frase [0]. Outra frase [7]. A frase certa [6].";

        Assert.Equal([6], Citacoes.Extrair(resposta, totalDeTrechos: 6));
    }

    [Theory]
    [InlineData("Não encontrei essa informação nos documentos.")]
    [InlineData("A lei [2024] foi revogada.")] // ano entre colchetes não é citação
    [InlineData("Veja a nota [a].")]
    public void Extrair_SemCitacao_DevolveVazio(string resposta)
    {
        Assert.Empty(Citacoes.Extrair(resposta, totalDeTrechos: 6));
    }

    [Theory]
    [InlineData("O prazo é de 30 dias [2].", "O prazo é de 30 dias.")]
    [InlineData("A multa é de 2% [1, 3] e os juros de 1% [2].", "A multa é de 2% e os juros de 1%.")]
    [InlineData("Vale para os dois [1][2].", "Vale para os dois.")]
    [InlineData("A lei [2024] foi revogada [1].", "A lei [2024] foi revogada.")]
    [InlineData("Sem citações.", "Sem citações.")]
    public void Remover_TiraAsCitacoesEOEspacoAntesDelas(string texto, string esperado)
    {
        Assert.Equal(esperado, Citacoes.Remover(texto));
    }
}
