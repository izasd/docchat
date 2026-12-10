namespace DocChat.Core.Trechos;

/// <summary>Um pedaço do texto de uma página, a unidade que a busca encontra e o LLM recebe.</summary>
/// <param name="Pagina">Página de onde o trecho saiu, começando em 1. É a página citada nas respostas.</param>
/// <param name="Ordem">Posição do trecho no documento, começando em 0.</param>
/// <param name="Conteudo">O texto do trecho, com as quebras de linha da página.</param>
public record Trecho(int Pagina, int Ordem, string Conteudo);
