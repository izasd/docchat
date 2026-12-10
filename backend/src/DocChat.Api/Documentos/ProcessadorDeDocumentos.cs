using DocChat.Api.IA;
using DocChat.Core.Documentos;
using DocChat.Core.Trechos;
using DocChat.Infra.Dados;
using DocChat.Infra.IA;
using DocChat.Infra.Pdf;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace DocChat.Api.Documentos;

/// <summary>
/// Prepara um documento enviado para a busca: extrai o texto do PDF, divide em trechos e gera os
/// embeddings. Quem chama é o <see cref="ProcessamentoEmSegundoPlano"/>, um documento por vez.
/// </summary>
public class ProcessadorDeDocumentos(
    AppDbContext db,
    IEmbeddingGenerator<string, Embedding<float>> gerador,
    IOptions<OpcoesDeIA> opcoes,
    ILogger<ProcessadorDeDocumentos> logger)
{
    /// <summary>Leva o documento de Pendente para Processando e, no fim, para Pronto ou Erro.</summary>
    public async Task ProcessarAsync(Guid documentoId, CancellationToken ct)
    {
        // Só assume o documento se ele ainda estiver Pendente: um documento apagado, ou que entrou
        // duas vezes na fila, não é processado de novo.
        var assumidos = await db.Documents
            .Where(d => d.Id == documentoId && d.Status == StatusDocumento.Pendente)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.Status, StatusDocumento.Processando), ct);

        if (assumidos == 0)
        {
            return;
        }

        var conteudo = await db.DocumentFiles
            .Where(a => a.DocumentId == documentoId)
            .Select(a => a.Conteudo)
            .SingleOrDefaultAsync(ct);

        if (conteudo is null)
        {
            // O documento foi apagado agora há pouco (e aí não há o que gravar) ou ficou sem o PDF.
            await ConcluirAsync(documentoId, StatusDocumento.Erro, RegrasDeDocumento.MensagemFalhaInesperada, [], [], ct);
            return;
        }

        var paginas = LeitorDePdf.ExtrairTexto(conteudo);

        if (RegrasDeDocumento.NenhumaPaginaComTexto(paginas))
        {
            await ConcluirAsync(documentoId, StatusDocumento.Erro, RegrasDeDocumento.MensagemSemTexto, [], [], ct);
            return;
        }

        var registrosDePaginas = paginas
            .Select((texto, indice) => new DocumentPage { DocumentId = documentoId, Numero = indice + 1, Texto = texto })
            .ToList();

        var trechos = DivisorDeTrechos.Dividir(paginas);

        IReadOnlyList<Pgvector.Vector> vetores;
        try
        {
            vetores = await gerador.GerarEmLotesAsync(
                trechos.Select(t => t.Conteudo).ToList(), opcoes.Value.TamanhoDoLote, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Falha ao gerar os embeddings do documento {DocumentoId}.", documentoId);

            // As páginas ficam guardadas mesmo assim: são elas que a rota de páginas mostra, e dá
            // para gerar os trechos de novo a partir delas.
            await ConcluirAsync(documentoId, StatusDocumento.Erro, RegrasDeDocumento.MensagemFalhaNaIA, registrosDePaginas, [], ct);
            return;
        }

        var registrosDeTrechos = trechos
            .Zip(vetores, (trecho, vetor) => new Chunk
            {
                DocumentId = documentoId,
                Ordem = trecho.Ordem,
                Pagina = trecho.Pagina,
                Conteudo = trecho.Conteudo,
                Embedding = vetor,
            })
            .ToList();

        await ConcluirAsync(documentoId, StatusDocumento.Pronto, null, registrosDePaginas, registrosDeTrechos, ct);
    }

    /// <summary>Marca o erro de um documento cujo processamento parou no meio por uma exceção.</summary>
    public Task MarcarFalhaInesperadaAsync(Guid documentoId, CancellationToken ct) =>
        ConcluirAsync(documentoId, StatusDocumento.Erro, RegrasDeDocumento.MensagemFalhaInesperada, [], [], ct);

    /// <summary>
    /// Grava o resultado de uma vez só, numa transação: o status final, as páginas e os trechos. E
    /// apaga o PDF, que não é mais necessário.
    /// </summary>
    private async Task ConcluirAsync(
        Guid documentoId, StatusDocumento status, string? erro,
        List<DocumentPage> paginas, List<Chunk> trechos, CancellationToken ct)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(ct);

        // Este UPDATE também trava a linha do documento até o fim da transação. Se a pessoa apagar
        // o documento agora, o DELETE espera e leva junto as páginas e os trechos gravados aqui; se
        // ela apagou antes, nenhuma linha muda e não há o que gravar.
        var atualizados = await db.Documents
            .Where(d => d.Id == documentoId && d.Status == StatusDocumento.Processando)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Status, status)
                .SetProperty(d => d.Erro, erro), ct);

        if (atualizados == 0)
        {
            return;
        }

        db.DocumentPages.AddRange(paginas);
        db.Chunks.AddRange(trechos);
        await db.SaveChangesAsync(ct);

        await db.DocumentFiles.Where(a => a.DocumentId == documentoId).ExecuteDeleteAsync(ct);

        await transacao.CommitAsync(ct);
    }
}
