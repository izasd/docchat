namespace DocChat.Core.Trechos;

/// <summary>
/// Divide o texto de um documento em trechos para a busca por similaridade.
/// </summary>
/// <remarks>
/// Um trecho nunca atravessa páginas: assim cada um tem uma página só, e a citação de uma resposta
/// aponta para o lugar exato. Uma página que cabe num trecho vira um trecho; uma página longa é
/// dividida em trechos que se sobrepõem, cortados de preferência no fim de um parágrafo ou de uma
/// frase.
/// </remarks>
public static class DivisorDeTrechos
{
    /// <param name="paginas">O texto de cada página, na ordem: o item 0 é a página 1.</param>
    public static IReadOnlyList<Trecho> Dividir(IReadOnlyList<string> paginas, OpcoesDeDivisao? opcoes = null)
    {
        opcoes ??= OpcoesDeDivisao.Padrao;
        opcoes.Validar();

        var trechos = new List<Trecho>();
        for (var indice = 0; indice < paginas.Count; indice++)
        {
            foreach (var conteudo in DividirPagina(paginas[indice], opcoes))
            {
                trechos.Add(new Trecho(Pagina: indice + 1, Ordem: trechos.Count, conteudo));
            }
        }

        return trechos;
    }

    /// <summary>Uma palavra é uma sequência de caracteres sem espaço; guarda onde ela começa e termina no texto.</summary>
    private readonly record struct Palavra(int Inicio, int Fim);

    private static IEnumerable<string> DividirPagina(string texto, OpcoesDeDivisao opcoes)
    {
        var palavras = EncontrarPalavras(texto);
        if (palavras.Count == 0)
        {
            yield break; // página sem texto não vira trecho
        }

        // Os trechos vão da palavra "inicio" até a anterior a "fim".
        var inicio = 0;
        while (palavras.Count - inicio > opcoes.MaximoDePalavras)
        {
            var fim = EscolherFim(texto, palavras, inicio, opcoes);
            yield return Recortar(texto, palavras, inicio, fim);

            inicio = fim - opcoes.PalavrasDeSobreposicao;
        }

        yield return Recortar(texto, palavras, inicio, palavras.Count);
    }

    /// <summary>
    /// Escolhe onde termina o trecho que começa em <paramref name="inicio"/>, entre o mínimo e o
    /// máximo de palavras: de preferência no fim de um parágrafo, depois no fim de uma frase e,
    /// sem nenhum dos dois, no máximo.
    /// </summary>
    private static int EscolherFim(string texto, List<Palavra> palavras, int inicio, OpcoesDeDivisao opcoes)
    {
        var menorFim = inicio + opcoes.MinimoDePalavras;

        // Sem este limite, uma página com 801 palavras viraria um trecho de 800 e um último trecho
        // de 101 palavras com 100 repetidas. Cortando antes, o último trecho chega ao mínimo, ou o
        // mais perto dele que der.
        var fimQueDeixaUmUltimoTrechoMinimo = palavras.Count - opcoes.MinimoDePalavras + opcoes.PalavrasDeSobreposicao;
        var maiorFim = Math.Min(inicio + opcoes.MaximoDePalavras, Math.Max(menorFim, fimQueDeixaUmUltimoTrechoMinimo));

        for (var fim = maiorFim; fim >= menorFim; fim--)
        {
            if (TerminaParagrafo(texto, palavras, fim - 1))
            {
                return fim;
            }
        }

        for (var fim = maiorFim; fim >= menorFim; fim--)
        {
            if (TerminaFrase(texto, palavras[fim - 1]))
            {
                return fim;
            }
        }

        return maiorFim;
    }

    /// <summary>Entre a palavra e a seguinte há uma linha em branco.</summary>
    private static bool TerminaParagrafo(string texto, List<Palavra> palavras, int indice)
    {
        var quebrasDeLinha = 0;
        for (var i = palavras[indice].Fim; i < palavras[indice + 1].Inicio; i++)
        {
            if (texto[i] == '\n' && ++quebrasDeLinha == 2)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A palavra termina em ponto final, de exclamação ou de interrogação, mesmo antes de aspas ou parênteses.</summary>
    private static bool TerminaFrase(string texto, Palavra palavra)
    {
        var ultimo = palavra.Fim - 1;
        while (ultimo > palavra.Inicio && texto[ultimo] is '"' or '\'' or ')' or ']' or '»' or '”' or '’')
        {
            ultimo--;
        }

        return texto[ultimo] is '.' or '!' or '?' or '…';
    }

    private static List<Palavra> EncontrarPalavras(string texto)
    {
        var palavras = new List<Palavra>();
        var inicio = -1;

        for (var i = 0; i < texto.Length; i++)
        {
            if (char.IsWhiteSpace(texto[i]))
            {
                if (inicio >= 0)
                {
                    palavras.Add(new Palavra(inicio, i));
                    inicio = -1;
                }
            }
            else if (inicio < 0)
            {
                inicio = i;
            }
        }

        if (inicio >= 0)
        {
            palavras.Add(new Palavra(inicio, texto.Length));
        }

        return palavras;
    }

    /// <summary>O texto original da primeira à última palavra, com as quebras de linha entre elas.</summary>
    private static string Recortar(string texto, List<Palavra> palavras, int inicio, int fim) =>
        texto[palavras[inicio].Inicio..palavras[fim - 1].Fim];
}
