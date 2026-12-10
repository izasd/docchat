using System.Net;
using DocChat.Infra.Busca;
using DocChat.Infra.Dados;
using DocChat.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DocChat.IntegrationTests;

[Collection(ColecaoDaApi.Nome)]
public class BuscaTests(ApiFactory api)
{
    private const string PerguntaSobreMulta = "Qual a multa por atraso no pagamento?";

    [Fact]
    public async Task Busca_DevolvePrimeiroOTrechoMaisParecidoComAPergunta()
    {
        var ana = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("contrato.pdf",
            "O prazo de entrega dos equipamentos e de trinta dias corridos.",
            "Em caso de atraso no pagamento sera cobrada multa de dois por cento.",
            "A sede da empresa fica na Avenida Paulista em Sao Paulo.");

        var trechos = await BuscarAsync(ana, PerguntaSobreMulta);

        Assert.Equal(3, trechos.Count);
        Assert.Equal(("contrato.pdf", 2), (trechos[0].NomeArquivo, trechos[0].Pagina));
        Assert.Equal(trechos.OrderByDescending(t => t.Similaridade), trechos);
    }

    [Fact]
    public async Task Busca_NuncaDevolveTrechosDeOutraPessoa()
    {
        var ana = await api.CriarPessoaAsync();
        var bruno = await api.CriarPessoaAsync();
        var daAna = await ana.EnviarPdfProntoAsync("regulamento.pdf", "A biblioteca funciona das oito as dezoito horas.");

        // O PDF do Bruno repete a pergunta: seria o primeiro resultado se a busca não filtrasse por usuário.
        var doBruno = await bruno.EnviarPdfProntoAsync("contrato.pdf", $"{PerguntaSobreMulta} A multa por atraso no pagamento e de dez por cento.");

        var daBuscaDaAna = await BuscarAsync(ana, PerguntaSobreMulta);
        var daBuscaDoBruno = await BuscarAsync(bruno, PerguntaSobreMulta);

        Assert.Equal([daAna.Id], daBuscaDaAna.Select(t => t.DocumentoId));
        Assert.Equal([doBruno.Id], daBuscaDoBruno.Select(t => t.DocumentoId));
    }

    [Fact]
    public async Task Busca_PeloIndice_AchaOsTrechosDaPessoaMesmoComOsMaisParecidosSendoDeOutra()
    {
        var ana = await api.CriarPessoaAsync();
        var bruno = await api.CriarPessoaAsync();
        var daAna = await ana.EnviarPdfProntoAsync("regulamento.pdf",
            "Biblioteca: a multa por atraso na devolucao e de um real.",
            "Biblioteca: o pagamento da multa por atraso e feito no balcao.");

        // 60 trechos do Bruno ainda mais parecidos com a pergunta que os da Ana: mais do que os 40
        // candidatos que o índice HNSW examina por padrão (hnsw.ef_search). Cada página tem uma
        // palavra só dela, porque vetores idênticos ocupam um único lugar no índice.
        var paginasDoBruno = Enumerable.Range(1, 60).Select(i => $"{PerguntaSobreMulta} Resposta codigo{i}.").ToArray();
        await bruno.EnviarPdfProntoAsync("perguntas.pdf", paginasDoBruno);

        // Com poucos trechos o PostgreSQL prefere pegar os documentos da pessoa e ordenar os trechos
        // deles, um caminho exato em que o filtro nunca falha. Desligando a leitura da tabela inteira
        // e a ordenação, sobra só o índice HNSW, que é o caminho que ele escolhe quando o banco cresce.
        var opcoes = new DbContextOptionsBuilder<AppDbContext>();
        ConfiguracaoDoBanco.Configurar(opcoes, api.ConnectionString + ";Options=-c enable_seqscan=off -c enable_sort=off");
        await using var db = new AppDbContext(opcoes.Options);

        var trechos = await new BuscaDeTrechos(db, api.Embeddings).BuscarAsync(ana.Id, PerguntaSobreMulta, quantidade: 6);

        Assert.Equal([2, 1], trechos.Select(t => t.Pagina));
        Assert.All(trechos, t => Assert.Equal(daAna.Id, t.DocumentoId));
    }

    [Fact]
    public async Task Busca_ComDocumentosEscolhidos_ProcuraSoNeles()
    {
        var ana = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("contrato-2025.pdf", "A multa por atraso no pagamento e de dois por cento.");
        var contrato2026 = await ana.EnviarPdfProntoAsync("contrato-2026.pdf", "A multa por atraso no pagamento passou para tres por cento.");

        var trechos = await BuscarAsync(ana, PerguntaSobreMulta, documentos: contrato2026.Id);

        Assert.Equal([contrato2026.Id], trechos.Select(t => t.DocumentoId));
    }

    [Fact]
    public async Task Busca_DevolveNoMaximoAQuantidadePedida()
    {
        var ana = await api.CriarPessoaAsync();
        await ana.EnviarPdfProntoAsync("manual.pdf", Enumerable.Range(1, 10).Select(i => $"Secao {i} sobre multa e pagamento").ToArray());

        var trechos = await BuscarAsync(ana, PerguntaSobreMulta, quantidade: 3);

        Assert.Equal(3, trechos.Count);
    }

    [Fact]
    public async Task RotaDeTesteDaBusca_NaoExisteForaDoDesenvolvimento()
    {
        var ana = await api.CriarPessoaAsync();

        var resposta = await ana.Cliente.GetAsync($"/api/dev/busca?pergunta={Uri.EscapeDataString(PerguntaSobreMulta)}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    private async Task<IReadOnlyList<TrechoEncontrado>> BuscarAsync(
        Pessoa pessoa, string pergunta, int quantidade = 6, params Guid[] documentos)
    {
        using var escopo = api.Services.CreateScope();
        var busca = escopo.ServiceProvider.GetRequiredService<BuscaDeTrechos>();

        return await busca.BuscarAsync(pessoa.Id, pergunta, quantidade, documentos);
    }
}
