using DocChat.Infra.Dados;
using DocChat.Infra.IA;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Pgvector.EntityFrameworkCore;

namespace DocChat.Infra.Busca;

/// <param name="Similaridade">De -1 a 1 (1 = mesmo sentido): 1 menos a distância de cosseno.</param>
public record TrechoEncontrado(
    Guid DocumentoId, string NomeArquivo, int Pagina, int Ordem, string Conteudo, double Similaridade);

/// <summary>Encontra os trechos mais parecidos com uma pergunta, só entre os documentos de quem perguntou.</summary>
public class BuscaDeTrechos(AppDbContext db, IEmbeddingGenerator<string, Embedding<float>> gerador)
{
    /// <param name="usuarioId">Dono dos documentos. A busca nunca devolve trechos de outra pessoa.</param>
    /// <param name="documentos">Quando informado e não vazio, busca só nesses documentos (os de uma conversa).</param>
    public async Task<IReadOnlyList<TrechoEncontrado>> BuscarAsync(
        Guid usuarioId,
        string pergunta,
        int quantidade,
        IReadOnlyCollection<Guid>? documentos = null,
        CancellationToken ct = default)
    {
        var vetor = EmbeddingsEmLotes.ParaVetor(await gerador.GenerateAsync(pergunta, cancellationToken: ct));

        var consulta = db.Chunks.Where(t => t.Documento.UserId == usuarioId);

        if (documentos is { Count: > 0 })
        {
            var ids = documentos.ToArray();
            consulta = consulta.Where(t => ids.Contains(t.DocumentId));
        }

        // O índice HNSW devolve os vetores mais próximos do banco inteiro, e só depois o filtro por
        // usuário é aplicado. Se os mais próximos forem de outras pessoas, sobrariam menos trechos
        // que o pedido. A busca iterativa (pgvector 0.8+) continua varrendo o índice até achar
        // trechos suficientes que passem no filtro. SET LOCAL vale só dentro desta transação.
        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL hnsw.iterative_scan = relaxed_order", ct);

        var encontrados = await consulta
            .Select(t => new
            {
                t.DocumentId,
                t.Documento.NomeArquivo,
                t.Pagina,
                t.Ordem,
                t.Conteudo,
                Distancia = t.Embedding.CosineDistance(vetor),
            })
            .OrderBy(t => t.Distancia)
            .Take(quantidade)
            .ToListAsync(ct);

        await transacao.CommitAsync(ct);

        // Com relaxed_order o índice pode devolver alguns trechos levemente fora de ordem.
        return encontrados
            .OrderBy(t => t.Distancia)
            .Select(t => new TrechoEncontrado(t.DocumentId, t.NomeArquivo, t.Pagina, t.Ordem, t.Conteudo, 1 - t.Distancia))
            .ToList();
    }
}
