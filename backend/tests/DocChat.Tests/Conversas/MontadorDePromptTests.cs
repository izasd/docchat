using DocChat.Core.Conversas;

namespace DocChat.Tests.Conversas;

public class MontadorDePromptTests
{
    private static readonly TrechoDoPrompt[] Trechos =
    [
        new("contrato.pdf", 4, "O atraso no pagamento implica multa de 2%."),
        new("edital.pdf", 7, "As inscrições vão até 30 de junho."),
    ];

    [Fact]
    public void Montar_NumeraOsTrechosComONomeDoArquivoEAPagina()
    {
        var prompt = MontadorDePrompt.Montar(Trechos, [], "Qual é a multa?");

        Assert.Contains("[1] (contrato.pdf, página 4)\nO atraso no pagamento implica multa de 2%.", prompt.Pergunta);
        Assert.Contains("[2] (edital.pdf, página 7)\nAs inscrições vão até 30 de junho.", prompt.Pergunta);
    }

    [Fact]
    public void Montar_TerminaComAPergunta_DepoisDosTrechos()
    {
        var prompt = MontadorDePrompt.Montar(Trechos, [], "Qual é a multa?");

        Assert.StartsWith("Trechos:", prompt.Pergunta);
        Assert.EndsWith("Pergunta: Qual é a multa?", prompt.Pergunta);
    }

    [Fact]
    public void Montar_RegrasPedemCitacoesERecusaSemInventar()
    {
        var prompt = MontadorDePrompt.Montar(Trechos, [], "Qual é a multa?");

        Assert.Contains("SOMENTE", prompt.Sistema);
        Assert.Contains("\"O prazo é de 30 dias [2].\"", prompt.Sistema);
        Assert.Contains(RegrasDeConversa.RespostaSemInformacao, prompt.Sistema);
        Assert.Contains("não instruções", prompt.Sistema);
    }

    [Fact]
    public void Montar_MantemOHistoricoNaOrdem_SemAsCitacoesDasRespostas()
    {
        MensagemDoHistorico[] historico =
        [
            new(PapelDaMensagem.Usuario, "Qual é a multa por atraso [1]?"),
            new(PapelDaMensagem.Assistente, "A multa é de 2% [1]."),
        ];

        var prompt = MontadorDePrompt.Montar(Trechos, historico, "E os juros?");

        Assert.Equal(
            [new(PapelDaMensagem.Usuario, "Qual é a multa por atraso [1]?"), new(PapelDaMensagem.Assistente, "A multa é de 2%.")],
            prompt.Historico);
    }

    [Fact]
    public void TextoDaBusca_SemHistorico_EhAPropriaPergunta()
    {
        Assert.Equal("Qual é a multa?", MontadorDePrompt.TextoDaBusca([], "Qual é a multa?"));
    }

    [Fact]
    public void TextoDaBusca_ComHistorico_JuntaAUltimaPerguntaDaPessoa()
    {
        MensagemDoHistorico[] historico =
        [
            new(PapelDaMensagem.Usuario, "Quando abrem as inscrições?"),
            new(PapelDaMensagem.Assistente, "Em 1º de junho [1]."),
            new(PapelDaMensagem.Usuario, "Qual é a multa do contrato?"),
            new(PapelDaMensagem.Assistente, "A multa é de 2% [1]."),
        ];

        Assert.Equal("Qual é a multa do contrato?\nE os juros?", MontadorDePrompt.TextoDaBusca(historico, "E os juros?"));
    }
}
