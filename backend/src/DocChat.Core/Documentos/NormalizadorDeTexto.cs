using System.Globalization;
using System.Text;

namespace DocChat.Core.Documentos;

/// <summary>Limpa o texto extraído de uma página antes de ele ser guardado e dividido em trechos.</summary>
public static class NormalizadorDeTexto
{
    /// <summary>
    /// Deixa uma linha por linha do PDF, com no máximo uma linha em branco entre os parágrafos.
    /// Dentro de cada linha, qualquer sequência de espaços (tab, espaço não separável...) vira um
    /// espaço só, e saem os caracteres invisíveis e de controle, como o \0, que o PostgreSQL
    /// recusa em colunas de texto.
    /// </summary>
    public static string Normalizar(string texto)
    {
        var resultado = new StringBuilder(texto.Length);
        var houveLinhaEmBranco = false;

        foreach (var linha in texto.ReplaceLineEndings("\n").Split('\n'))
        {
            var limpa = LimparLinha(linha);
            if (limpa.Length == 0)
            {
                houveLinhaEmBranco = true;
                continue;
            }

            if (resultado.Length > 0)
            {
                resultado.Append(houveLinhaEmBranco ? "\n\n" : "\n");
            }

            resultado.Append(limpa);
            houveLinhaEmBranco = false;
        }

        return resultado.ToString();
    }

    private static string LimparLinha(string linha)
    {
        var resultado = new StringBuilder(linha.Length);
        var espacoPendente = false;

        foreach (var c in linha)
        {
            if (char.IsWhiteSpace(c))
            {
                espacoPendente = resultado.Length > 0;
                continue;
            }

            if (char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)
            {
                continue; // \0, hífen opcional (U+00AD), espaço de largura zero (U+200B)...
            }

            if (espacoPendente)
            {
                resultado.Append(' ');
                espacoPendente = false;
            }

            resultado.Append(c);
        }

        return resultado.ToString();
    }
}
