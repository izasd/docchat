using DocChat.Core.Documentos;
using DocChat.Infra.Dados;
using Microsoft.EntityFrameworkCore;

namespace DocChat.Api.Documentos;

/// <summary>
/// Processa os documentos da <see cref="FilaDeDocumentos"/> enquanto a API está no ar, para que o
/// upload responda na hora em vez de esperar a extração do texto e os embeddings.
/// </summary>
public class ProcessamentoEmSegundoPlano(
    FilaDeDocumentos fila,
    IServiceScopeFactory escopos,
    ILogger<ProcessamentoEmSegundoPlano> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await RecolocarPendentesNaFilaAsync(ct);

        // Um documento por vez: a cota gratuita da IA é pequena, e processar vários ao mesmo tempo
        // só faria todos esperarem por ela.
        await foreach (var documentoId in fila.LerAsync(ct))
        {
            await ProcessarAsync(documentoId, ct);
        }
    }

    /// <summary>
    /// Ao subir, coloca na fila os documentos que a API não terminou de processar antes de parar.
    /// </summary>
    private async Task RecolocarPendentesNaFilaAsync(CancellationToken ct)
    {
        try
        {
            await using var escopo = escopos.CreateAsyncScope();
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();

            // Os que estavam em Processando foram interrompidos no meio e recomeçam do zero. Isso
            // supõe uma instância só da API: com várias, outra poderia estar processando agora.
            await db.Documents
                .Where(d => d.Status == StatusDocumento.Processando)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Status, StatusDocumento.Pendente), ct);

            var pendentes = await db.Documents
                .Where(d => d.Status == StatusDocumento.Pendente)
                .OrderBy(d => d.CriadoEm)
                .Select(d => d.Id)
                .ToListAsync(ct);

            foreach (var documentoId in pendentes)
            {
                fila.Enfileirar(documentoId);
            }

            if (pendentes.Count > 0)
            {
                logger.LogInformation("{Quantidade} documento(s) pendente(s) voltaram para a fila.", pendentes.Count);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Sem banco, a API inteira está com problemas; os uploads novos continuam entrando na
            // fila, e os pendentes antigos voltam na próxima vez que a API subir.
            logger.LogError(ex, "Não foi possível recolocar os documentos pendentes na fila.");
        }
    }

    private async Task ProcessarAsync(Guid documentoId, CancellationToken ct)
    {
        try
        {
            // Um escopo por documento: cada um usa um DbContext novo, como uma requisição.
            await using var escopo = escopos.CreateAsyncScope();
            await escopo.ServiceProvider.GetRequiredService<ProcessadorDeDocumentos>().ProcessarAsync(documentoId, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Uma exceção aqui derrubaria a API inteira (é o padrão de BackgroundService), então o
            // erro fica só neste documento e a fila segue. Se a API estiver parando (ct cancelado),
            // o documento fica em Processando e é retomado quando ela subir de novo.
            logger.LogError(ex, "Erro inesperado ao processar o documento {DocumentoId}.", documentoId);
            await MarcarFalhaAsync(documentoId, ct);
        }
    }

    private async Task MarcarFalhaAsync(Guid documentoId, CancellationToken ct)
    {
        try
        {
            // Escopo novo: o DbContext do processamento pode ter ficado com alterações pela metade.
            await using var escopo = escopos.CreateAsyncScope();
            await escopo.ServiceProvider.GetRequiredService<ProcessadorDeDocumentos>().MarcarFalhaInesperadaAsync(documentoId, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Não foi possível marcar o erro do documento {DocumentoId}.", documentoId);
        }
    }
}
