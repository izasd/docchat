using DocChat.Api.IA;
using DocChat.Core.Documentos;
using DocChat.Core.Trechos;
using DocChat.Infra.Dados;
using DocChat.Infra.IA;
using DocChat.Infra.Pdf;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace DocChat.Api.Documentos;

/// <summary>Prepara um PDF para a busca: extrai o texto, divide em trechos e gera os embeddings.</summary>
public class ProcessadorDeDocumentos(
    IEmbeddingGenerator<string, Embedding<float>> gerador,
    IOptions<OpcoesDeIA> opcoes,
    ILogger<ProcessadorDeDocumentos> logger)
{
    /// <summary>
    /// Preenche as páginas e os trechos do documento e deixa o status em Pronto, ou em Erro com o
    /// motivo. Não salva no banco.
    /// </summary>
    public async Task ProcessarAsync(Document documento, byte[] conteudo, CancellationToken ct)
    {
        var paginas = LeitorDePdf.ExtrairTexto(conteudo);

        if (RegrasDeDocumento.NenhumaPaginaComTexto(paginas))
        {
            MarcarErro(documento, RegrasDeDocumento.MensagemSemTexto);
            return;
        }

        // As páginas ficam guardadas mesmo se os embeddings falharem: são elas que a rota de
        // páginas mostra, e dá para gerar os trechos de novo a partir delas.
        documento.Paginas = paginas
            .Select((texto, indice) => new DocumentPage { Numero = indice + 1, Texto = texto })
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
            logger.LogError(ex, "Falha ao gerar os embeddings do documento {NomeArquivo}.", documento.NomeArquivo);
            MarcarErro(documento, RegrasDeDocumento.MensagemFalhaNaIA);
            return;
        }

        documento.Trechos = trechos
            .Zip(vetores, (trecho, vetor) => new Chunk
            {
                Ordem = trecho.Ordem,
                Pagina = trecho.Pagina,
                Conteudo = trecho.Conteudo,
                Embedding = vetor,
            })
            .ToList();

        documento.Status = StatusDocumento.Pronto;
        documento.Erro = null;
    }

    private static void MarcarErro(Document documento, string mensagem)
    {
        documento.Status = StatusDocumento.Erro;
        documento.Erro = mensagem;
    }
}
