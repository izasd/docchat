namespace DocChat.Infra.Dados;

/// <summary>
/// Texto extraído de uma página do PDF. É o que aparece quando alguém abre a fonte citada numa
/// resposta, e é dele que saem os trechos usados na busca.
/// </summary>
public class DocumentPage
{
    public Guid DocumentId { get; set; }

    /// <summary>Começa em 1, como nos leitores de PDF.</summary>
    public int Numero { get; set; }

    /// <summary>Já normalizado; vazio numa página que só tem imagens.</summary>
    public required string Texto { get; set; }
}
