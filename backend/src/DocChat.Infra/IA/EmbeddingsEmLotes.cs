using DocChat.Infra.Dados;
using Microsoft.Extensions.AI;
using Pgvector;

namespace DocChat.Infra.IA;

public static class EmbeddingsEmLotes
{
    /// <summary>
    /// Gera os embeddings de todos os textos, mandando <paramref name="tamanhoDoLote"/> textos por
    /// chamada em vez de um por um: um documento de 200 trechos vira 7 chamadas, não 200. Devolve
    /// os vetores na mesma ordem dos textos.
    /// </summary>
    public static async Task<IReadOnlyList<Vector>> GerarEmLotesAsync(
        this IEmbeddingGenerator<string, Embedding<float>> gerador,
        IReadOnlyList<string> textos,
        int tamanhoDoLote,
        CancellationToken ct = default)
    {
        var vetores = new List<Vector>(textos.Count);

        foreach (var lote in textos.Chunk(tamanhoDoLote))
        {
            var embeddings = await gerador.GenerateAsync(lote, cancellationToken: ct);

            if (embeddings.Count != lote.Length)
            {
                throw new InvalidOperationException(
                    $"O modelo de embeddings devolveu {embeddings.Count} vetores para um lote de {lote.Length} textos.");
            }

            vetores.AddRange(embeddings.Select(ParaVetor));
        }

        return vetores;
    }

    /// <summary>Converte para o tipo do pgvector, conferindo se o tamanho bate com o da coluna do banco.</summary>
    public static Vector ParaVetor(Embedding<float> embedding)
    {
        if (embedding.Vector.Length != Chunk.DimensoesDoEmbedding)
        {
            throw new InvalidOperationException(
                $"O modelo de embeddings devolveu vetores de {embedding.Vector.Length} dimensões, mas a coluna " +
                $"Embedding do banco tem {Chunk.DimensoesDoEmbedding}. Trocar de modelo exige uma migration e gerar " +
                "os embeddings de todos os documentos de novo.");
        }

        return new Vector(embedding.Vector);
    }
}
