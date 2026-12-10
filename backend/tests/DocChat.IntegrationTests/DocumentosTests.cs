using System.Net;
using DocChat.Api.Documentos;
using DocChat.Core.Documentos;
using DocChat.Infra.Dados;
using DocChat.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;

namespace DocChat.IntegrationTests;

[Collection(ColecaoDaApi.Nome)]
public class DocumentosTests(ApiFactory api)
{
    [Fact]
    public async Task Upload_GuardaUmTrechoComEmbeddingParaCadaPagina()
    {
        var pessoa = await api.CriarPessoaAsync();
        var pdf = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Arquivos", "contrato.pdf"));

        var enviado = await ClienteDaApi.LerAsync<DocumentoResponse>(
            await pessoa.EnviarArquivoAsync("contrato.pdf", pdf), HttpStatusCode.Accepted);
        var documento = await pessoa.EsperarProcessamentoAsync(enviado.Id);

        Assert.Equal(StatusDocumento.Pronto, documento.Status);

        await using var db = api.CriarDbContext();
        var trechos = await db.Chunks.Where(t => t.DocumentId == documento.Id).OrderBy(t => t.Ordem).ToListAsync();
        Assert.Equal([1, 2, 3], trechos.Select(t => t.Pagina));
        Assert.StartsWith("Pagamento e multas", trechos[1].Conteudo);
        Assert.All(trechos, t => Assert.Equal(Chunk.DimensoesDoEmbedding, t.Embedding.ToArray().Length));

        // O PDF só fica guardado até o processamento terminar.
        Assert.False(await db.DocumentFiles.AnyAsync(a => a.DocumentId == documento.Id));
    }

    [Fact]
    public async Task Upload_PdfSemTexto_DocumentoFicaComErro()
    {
        var pessoa = await api.CriarPessoaAsync();

        // Páginas em branco: o mesmo que sobra de um PDF escaneado, que só tem imagens.
        var documento = await pessoa.EnviarPdfEEsperarAsync("escaneado.pdf", "", "");

        Assert.Equal(StatusDocumento.Erro, documento.Status);
        Assert.Equal(RegrasDeDocumento.MensagemSemTexto, documento.Erro);

        await using var db = api.CriarDbContext();
        Assert.False(await db.DocumentFiles.AnyAsync(a => a.DocumentId == documento.Id));
    }

    [Fact]
    public async Task Upload_GeraOsEmbeddingsEmLotes()
    {
        var pessoa = await api.CriarPessoaAsync();
        var paginas = Enumerable.Range(1, 40).Select(i => $"Pagina {i} do manual de instrucoes").ToArray();
        var lotesAntes = api.Embeddings.Lotes.Count;

        await pessoa.EnviarPdfProntoAsync("manual.pdf", paginas);

        // 40 trechos (um por página) em lotes de até 32: duas chamadas, não 40.
        Assert.Equal([32, 8], api.Embeddings.Lotes.Skip(lotesAntes));
    }

    [Fact]
    public async Task Upload_QuandoAIAFalha_DocumentoFicaComErroMasGuardaAsPaginas()
    {
        var pessoa = await api.CriarPessoaAsync();
        api.Embeddings.FalharNasProximasChamadas();

        var documento = await pessoa.EnviarPdfEEsperarAsync("edital.pdf", "Edital de abertura do concurso publico");

        Assert.Equal(StatusDocumento.Erro, documento.Status);
        Assert.Equal(RegrasDeDocumento.MensagemFalhaNaIA, documento.Erro);

        var pagina = await ClienteDaApi.LerAsync<PaginaResponse>(
            await pessoa.Cliente.GetAsync($"/api/documentos/{documento.Id}/paginas/1"), HttpStatusCode.OK);
        Assert.Equal("Edital de abertura do concurso publico", pagina.Texto);

        await using var db = api.CriarDbContext();
        Assert.False(await db.Chunks.AnyAsync(t => t.DocumentId == documento.Id));
    }

    [Fact]
    public async Task Apagar_RemoveAsPaginasEOsTrechos()
    {
        var pessoa = await api.CriarPessoaAsync();
        var documento = await pessoa.EnviarPdfProntoAsync("manual.pdf", "Capitulo 1 sobre instalacao", "Capitulo 2 sobre manutencao");

        var resposta = await pessoa.Cliente.DeleteAsync($"/api/documentos/{documento.Id}");

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        await using var db = api.CriarDbContext();
        Assert.False(await db.Documents.AnyAsync(d => d.Id == documento.Id));
        Assert.False(await db.DocumentPages.AnyAsync(p => p.DocumentId == documento.Id));
        Assert.False(await db.Chunks.AnyAsync(t => t.DocumentId == documento.Id));
    }

    [Fact]
    public async Task DocumentoDeOutraPessoa_RespondeComoSeNaoExistisse()
    {
        var ana = await api.CriarPessoaAsync();
        var bruno = await api.CriarPessoaAsync();
        var documento = await ana.EnviarPdfProntoAsync("contrato.pdf", "Clausula primeira do contrato de aluguel");

        Assert.Equal(HttpStatusCode.NotFound, (await bruno.Cliente.GetAsync($"/api/documentos/{documento.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bruno.Cliente.GetAsync($"/api/documentos/{documento.Id}/paginas/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bruno.Cliente.DeleteAsync($"/api/documentos/{documento.Id}")).StatusCode);
        Assert.Empty(await ClienteDaApi.LerAsync<List<DocumentoResponse>>(await bruno.Cliente.GetAsync("/api/documentos"), HttpStatusCode.OK));

        // E continua lá para a dona.
        Assert.Equal(HttpStatusCode.OK, (await ana.Cliente.GetAsync($"/api/documentos/{documento.Id}")).StatusCode);
    }
}
