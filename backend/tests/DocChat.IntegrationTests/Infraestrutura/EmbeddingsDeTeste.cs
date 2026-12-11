using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocChat.Infra.Dados;
using Microsoft.Extensions.AI;

namespace DocChat.IntegrationTests.Infraestrutura;

/// <summary>
/// Gerador de embeddings falso, para os testes não dependerem da API de IA nem gastarem cota.
/// </summary>
/// <remarks>
/// Os vetores ainda têm significado: cada palavra (sem acentos, em minúsculas) soma 1 numa posição
/// do vetor escolhida pelo hash dela. Textos com palavras em comum ficam próximos, então a busca
/// acha o trecho que fala do mesmo assunto da pergunta, como faria com um modelo de verdade.
/// </remarks>
public sealed partial class EmbeddingsDeTeste : IEmbeddingGenerator<string, Embedding<float>>
{
    private int _falhasPendentes;
    private TaskCompletionSource? _espera;

    /// <summary>Quantos textos chegaram em cada chamada, na ordem.</summary>
    public ConcurrentQueue<int> Lotes { get; } = new();

    /// <summary>Todos os textos recebidos, na ordem (trechos dos uploads e textos das buscas).</summary>
    public ConcurrentQueue<string> Textos { get; } = new();

    /// <summary>Faz as próximas <paramref name="vezes"/> chamadas falharem, como a API fora do ar.</summary>
    public void FalharNasProximasChamadas(int vezes = 1) => Volatile.Write(ref _falhasPendentes, vezes);

    /// <summary>
    /// Faz as chamadas esperarem até o retorno ser descartado, como uma API de IA lenta: o documento
    /// fica parado em Processando. Use com <c>using</c>, para liberar mesmo se o teste falhar.
    /// </summary>
    public IDisposable Segurar()
    {
        var espera = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Volatile.Write(ref _espera, espera);
        return new Liberacao(this, espera);
    }

    public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _espera) is { } espera)
        {
            await espera.Task.WaitAsync(cancellationToken);
        }

        if (Volatile.Read(ref _falhasPendentes) > 0 && Interlocked.Decrement(ref _falhasPendentes) >= 0)
        {
            throw new HttpRequestException("API de IA fora do ar (simulado no teste).");
        }

        var textos = values.ToList();
        Lotes.Enqueue(textos.Count);
        foreach (var texto in textos)
        {
            Textos.Enqueue(texto);
        }

        return new GeneratedEmbeddings<Embedding<float>>(textos.Select(t => new Embedding<float>(Vetor(t))));
    }

    private sealed class Liberacao(EmbeddingsDeTeste gerador, TaskCompletionSource espera) : IDisposable
    {
        public void Dispose()
        {
            Interlocked.CompareExchange(ref gerador._espera, null, espera);
            espera.TrySetResult();
        }
    }

    public static float[] Vetor(string texto)
    {
        var vetor = new float[Chunk.DimensoesDoEmbedding];

        foreach (var palavra in Palavras(texto))
        {
            vetor[Hash(palavra) % Chunk.DimensoesDoEmbedding] += 1;
        }

        // Um vetor só de zeros não tem direção, e a distância de cosseno com ele não existe.
        if (vetor.All(v => v == 0))
        {
            vetor[0] = 1;
        }

        var norma = MathF.Sqrt(vetor.Sum(v => v * v));
        return vetor.Select(v => v / norma).ToArray();
    }

    /// <summary>Palavras com mais de 2 letras (ignora "de", "a", "o"...), sem acentos e em minúsculas.</summary>
    private static IEnumerable<string> Palavras(string texto)
    {
        var semAcentos = string.Concat(texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

        return SeparadorDePalavras().Split(semAcentos.ToLowerInvariant()).Where(p => p.Length > 2);
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex SeparadorDePalavras();

    // FNV-1a: o mesmo resultado em qualquer execução (string.GetHashCode muda a cada processo).
    private static uint Hash(string palavra)
    {
        var hash = 2166136261u;
        foreach (var c in palavra)
        {
            hash = (hash ^ c) * 16777619u;
        }

        return hash;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
    }
}
