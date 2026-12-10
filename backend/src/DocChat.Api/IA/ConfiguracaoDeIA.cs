using System.ClientModel;
using DocChat.Api.Documentos;
using DocChat.Infra.Busca;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace DocChat.Api.IA;

public static class ConfiguracaoDeIA
{
    public static IServiceCollection AddIA(this IServiceCollection services, IConfiguration configuracao)
    {
        // Falha logo na inicialização se a URL ou a chave da API de IA estiverem faltando.
        services.AddOptions<OpcoesDeIA>()
            .Bind(configuracao.GetSection(OpcoesDeIA.Secao))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // O resto do código só conhece a interface IEmbeddingGenerator do Microsoft.Extensions.AI;
        // trocar de provedor é trocar só este registro.
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(provedor =>
        {
            var ia = provedor.GetRequiredService<IOptions<OpcoesDeIA>>().Value;
            var cliente = new OpenAIClient(new ApiKeyCredential(ia.ChaveDeApi), new OpenAIClientOptions { Endpoint = new Uri(ia.UrlBase) });

            return cliente.GetEmbeddingClient(ia.ModeloDeEmbeddings).AsIEmbeddingGenerator();
        });

        services.AddScoped<BuscaDeTrechos>();
        services.AddScoped<ProcessadorDeDocumentos>();

        return services;
    }
}
