using System.Net;
using DocChat.Api.Documentos;
using DocChat.Core.Documentos;
using DocChat.Infra.Dados;
using DocChat.IntegrationTests.Infraestrutura;
using DocChat.Tests.Pdf;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DocChat.IntegrationTests;

/// <summary>O caminho do PDF entre o upload e o status Pronto, feito em segundo plano.</summary>
[Collection(ColecaoDaApi.Nome)]
public class ProcessamentoTests(ApiFactory api)
{
    [Fact]
    public async Task Upload_RespondeNaHora_EOStatusMostraOAndamento()
    {
        var pessoa = await api.CriarPessoaAsync();
        DocumentoResponse enviado;

        using (api.Embeddings.Segurar())
        {
            var resposta = await pessoa.EnviarPdfAsync("manual.pdf", "Capitulo 1 sobre instalacao");
            enviado = await ClienteDaApi.LerAsync<DocumentoResponse>(resposta, HttpStatusCode.Accepted);

            Assert.Equal(StatusDocumento.Pendente, enviado.Status);
            Assert.Equal($"/api/documentos/{enviado.Id}", resposta.Headers.Location?.OriginalString);

            // Com a IA demorando, o documento fica em Processando.
            await pessoa.EsperarStatusAsync(enviado.Id, StatusDocumento.Processando);
        }

        Assert.Equal(StatusDocumento.Pronto, (await pessoa.EsperarProcessamentoAsync(enviado.Id)).Status);
    }

    [Fact]
    public async Task Apagar_DuranteOProcessamento_NaoDeixaNadaParaTrasEAFilaContinua()
    {
        var pessoa = await api.CriarPessoaAsync();
        Guid apagado;

        using (api.Embeddings.Segurar())
        {
            var enviado = await ClienteDaApi.LerAsync<DocumentoResponse>(
                await pessoa.EnviarPdfAsync("errado.pdf", "Arquivo enviado por engano"), HttpStatusCode.Accepted);
            apagado = enviado.Id;
            await pessoa.EsperarStatusAsync(apagado, StatusDocumento.Processando);

            Assert.Equal(HttpStatusCode.NoContent, (await pessoa.Cliente.DeleteAsync($"/api/documentos/{apagado}")).StatusCode);
        }

        // Este entra na fila depois do apagado, então quando ficar pronto o outro já foi concluído.
        await pessoa.EnviarPdfProntoAsync("certo.pdf", "Arquivo certo com o regulamento interno");

        await using var db = api.CriarDbContext();
        Assert.False(await db.Documents.AnyAsync(d => d.Id == apagado));
        Assert.False(await db.DocumentPages.AnyAsync(p => p.DocumentId == apagado));
        Assert.False(await db.Chunks.AnyAsync(t => t.DocumentId == apagado));
    }

    [Fact]
    public async Task DocumentoRepetidoNaFila_NaoEProcessadoDeNovo()
    {
        var pessoa = await api.CriarPessoaAsync();
        var documento = await pessoa.EnviarPdfProntoAsync("manual.pdf", "Capitulo 1 sobre instalacao");
        var lotesAntes = api.Embeddings.Lotes.Count;

        // Acontece quando a API sobe e recoloca na fila um documento que o upload também colocou.
        api.Services.GetRequiredService<FilaDeDocumentos>().Enfileirar(documento.Id);
        await pessoa.EnviarPdfProntoAsync("outro.pdf", "Outro documento qualquer");

        Assert.Equal(StatusDocumento.Pronto, (await pessoa.EsperarProcessamentoAsync(documento.Id)).Status);
        Assert.Single(api.Embeddings.Lotes.Skip(lotesAntes));
    }

    [Fact]
    public async Task ErroInesperado_FicaSoNoDocumentoEAFilaContinua()
    {
        var pessoa = await api.CriarPessoaAsync();

        // Bytes que não são um PDF. A rota de upload recusaria, então o documento é criado direto
        // no banco: é o jeito de provocar uma exceção no meio do processamento.
        var quebrado = await CriarDocumentoAsync(pessoa, StatusDocumento.Pendente, "isto nao e um pdf"u8.ToArray());
        api.Services.GetRequiredService<FilaDeDocumentos>().Enfileirar(quebrado);

        var documento = await pessoa.EsperarProcessamentoAsync(quebrado);
        Assert.Equal(StatusDocumento.Erro, documento.Status);
        Assert.Equal(RegrasDeDocumento.MensagemFalhaInesperada, documento.Erro);

        await pessoa.EnviarPdfProntoAsync("seguinte.pdf", "O proximo documento da fila");
    }

    [Fact]
    public async Task AoSubir_ApiRetomaOsDocumentosQueNaoTerminouDeProcessar()
    {
        var pessoa = await api.CriarPessoaAsync();

        // Como se a API tivesse parado com um documento na fila e outro no meio do processamento.
        var naFila = await CriarDocumentoAsync(pessoa, StatusDocumento.Pendente, PdfDeTeste.Criar("Documento que estava na fila"));
        var interrompido = await CriarDocumentoAsync(pessoa, StatusDocumento.Processando, PdfDeTeste.Criar("Documento interrompido no meio"));

        // Uma segunda instância da API, ligada ao mesmo banco, faz o papel da API reiniciada.
        await using var reiniciada = api.WithWebHostBuilder(_ => { });
        _ = reiniciada.Server;

        Assert.Equal(StatusDocumento.Pronto, (await pessoa.EsperarProcessamentoAsync(naFila)).Status);
        Assert.Equal(StatusDocumento.Pronto, (await pessoa.EsperarProcessamentoAsync(interrompido)).Status);
    }

    private async Task<Guid> CriarDocumentoAsync(Pessoa pessoa, StatusDocumento status, byte[] conteudo)
    {
        await using var db = api.CriarDbContext();

        var documento = new Document
        {
            UserId = pessoa.Id,
            NomeArquivo = "documento.pdf",
            TotalPaginas = 1,
            Status = status,
            CriadoEm = DateTime.UtcNow,
            Arquivo = new DocumentFile { Conteudo = conteudo },
        };

        db.Documents.Add(documento);
        await db.SaveChangesAsync();
        return documento.Id;
    }
}
