namespace DocChat.Api.Documentos;

public static class ConfiguracaoDoProcessamento
{
    /// <summary>
    /// A rota de upload guarda o PDF e coloca o documento na fila; o
    /// <see cref="ProcessamentoEmSegundoPlano"/> faz o resto.
    /// </summary>
    public static IServiceCollection AddProcessamentoDeDocumentos(this IServiceCollection services)
    {
        services.AddSingleton<FilaDeDocumentos>();
        services.AddScoped<ProcessadorDeDocumentos>();
        services.AddHostedService<ProcessamentoEmSegundoPlano>();

        return services;
    }
}
