using Pgvector;

namespace DocChat.Infra.Dados;

/// <summary>Um trecho de uma página, com o embedding usado na busca por similaridade.</summary>
public class Chunk
{
    /// <summary>
    /// Tamanho dos vetores do modelo de embeddings (bge-m3). A coluna do banco tem esse tamanho fixo:
    /// trocar para um modelo com outro tamanho exige uma migration e gerar os embeddings de novo.
    /// </summary>
    public const int DimensoesDoEmbedding = 1024;

    public Guid DocumentId { get; set; }

    public Document Documento { get; set; } = null!;

    /// <summary>Posição do trecho no documento, começando em 0.</summary>
    public int Ordem { get; set; }

    /// <summary>Página de onde o trecho saiu, começando em 1.</summary>
    public int Pagina { get; set; }

    public required string Conteudo { get; set; }

    public required Vector Embedding { get; set; }
}
