using DocChat.Core.Documentos;

namespace DocChat.Tests.Documentos;

public class NormalizadorDeTextoTests
{
    [Fact]
    public void Normalizar_JuntaEspacosRepetidosEAparaAsLinhas()
    {
        Assert.Equal("O prazo é de 30 dias.", NormalizadorDeTexto.Normalizar("   O  prazo\té de 30   dias.  "));
    }

    [Fact]
    public void Normalizar_TiraCaracteresDeControleEInvisiveis()
    {
        // \0 o PostgreSQL recusa; o hífen opcional e o espaço de largura zero só atrapalham a busca.
        Assert.Equal("contrato", NormalizadorDeTexto.Normalizar("con\u0000tra­to​"));
    }

    [Fact]
    public void Normalizar_MantemAcentosEEmojis()
    {
        Assert.Equal("Atenção: prazo 🙂", NormalizadorDeTexto.Normalizar("Atenção: prazo 🙂"));
    }

    [Fact]
    public void Normalizar_UniformizaAsQuebrasDeLinha()
    {
        Assert.Equal("um\ndois\ntrês", NormalizadorDeTexto.Normalizar("um\r\ndois\rtrês"));
    }

    [Fact]
    public void Normalizar_DeixaNoMaximoUmaLinhaEmBrancoEntreParagrafos()
    {
        Assert.Equal("primeiro\n\nsegundo", NormalizadorDeTexto.Normalizar("primeiro\n\n\n  \n\t\nsegundo"));
    }

    [Fact]
    public void Normalizar_TiraLinhasEmBrancoDoInicioEDoFim()
    {
        Assert.Equal("texto", NormalizadorDeTexto.Normalizar("\n\n  \ntexto\n\n"));
    }

    [Fact]
    public void Normalizar_TextoSoComEspacosViraVazio()
    {
        Assert.Equal("", NormalizadorDeTexto.Normalizar(" \n\t\n "));
    }
}
