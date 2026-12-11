using System.Text.RegularExpressions;

namespace DocChat.Core.Conversas;

/// <summary>
/// As citações que o modelo põe na resposta, como "[2]" ou "[1, 3]": cada número é um dos trechos
/// enviados no prompt.
/// </summary>
public static partial class Citacoes
{
    /// <summary>
    /// Os números citados, na ordem em que aparecem pela primeira vez. Números fora dos trechos
    /// enviados (ex.: [0] ou [9] quando foram 6 trechos) são ignorados.
    /// </summary>
    public static IReadOnlyList<int> Extrair(string resposta, int totalDeTrechos)
    {
        var numeros = new List<int>();

        foreach (Match citacao in Citacao().Matches(resposta))
        {
            foreach (var parte in citacao.Groups["numeros"].Value.Split(','))
            {
                if (int.TryParse(parte, out var numero) && numero >= 1 && numero <= totalDeTrechos && !numeros.Contains(numero))
                {
                    numeros.Add(numero);
                }
            }
        }

        return numeros;
    }

    /// <summary>
    /// O texto sem as citações. Usado nas respostas antigas que voltam no histórico: os números
    /// delas apontavam para os trechos de outra pergunta e só confundiriam o modelo.
    /// </summary>
    public static string Remover(string texto) => Citacao().Replace(texto, string.Empty);

    // Um a três dígitos (um ano como [2024] não é citação), separados por vírgula, entre colchetes.
    // Leva junto os espaços antes, para "30 dias [2]." virar "30 dias.".
    [GeneratedRegex(@"[ \t]*\[\s*(?<numeros>\d{1,3}(?:\s*,\s*\d{1,3})*)\s*\]")]
    private static partial Regex Citacao();
}
