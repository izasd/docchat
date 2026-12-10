namespace DocChat.Core.Trechos;

/// <summary>Tamanhos usados pelo <see cref="DivisorDeTrechos"/>, em palavras.</summary>
/// <param name="MinimoDePalavras">
/// Ao dividir uma página longa, nenhum trecho fica menor que isso, a não ser o último da página.
/// </param>
/// <param name="MaximoDePalavras">Nenhum trecho passa disso; uma página até esse tamanho vira um trecho só.</param>
/// <param name="PalavrasDeSobreposicao">
/// Quantas palavras do fim de um trecho se repetem no começo do seguinte, para uma ideia cortada
/// ao meio aparecer inteira em pelo menos um dos dois.
/// </param>
public record OpcoesDeDivisao(int MinimoDePalavras = 500, int MaximoDePalavras = 800, int PalavrasDeSobreposicao = 100)
{
    public static readonly OpcoesDeDivisao Padrao = new();

    public void Validar()
    {
        if (MinimoDePalavras < 1 || MaximoDePalavras < MinimoDePalavras)
        {
            throw new ArgumentException(
                $"O mínimo de palavras ({MinimoDePalavras}) precisa ser pelo menos 1 e no máximo {MaximoDePalavras}.");
        }

        // Se a sobreposição alcançasse o mínimo, um trecho novo poderia começar onde o anterior começou.
        if (PalavrasDeSobreposicao < 0 || PalavrasDeSobreposicao >= MinimoDePalavras)
        {
            throw new ArgumentException(
                $"A sobreposição ({PalavrasDeSobreposicao} palavras) precisa ficar entre 0 e o mínimo ({MinimoDePalavras}), sem chegar nele.");
        }
    }
}
