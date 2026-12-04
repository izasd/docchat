using DocChat.Core.Documentos;
using DocChat.Infra.Dados;

namespace DocChat.Api.Documentos;

public record DocumentoResponse(
    Guid Id, string NomeArquivo, int TotalPaginas, StatusDocumento Status, string? Erro, DateTime CriadoEm)
{
    public static DocumentoResponse De(Document documento) => new(
        documento.Id, documento.NomeArquivo, documento.TotalPaginas, documento.Status, documento.Erro, documento.CriadoEm);
}

public record PaginaResponse(Guid DocumentoId, string NomeArquivo, int Pagina, int TotalPaginas, string Texto);
