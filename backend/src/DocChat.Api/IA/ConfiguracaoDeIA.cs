using System.ClientModel;
using DocChat.Api.Conversas;
using DocChat.Infra.Busca;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace DocChat.Api.IA;

public static class ConfiguracaoDeIA
{
    public static IServiceCollection AddIA(this IServiceCollection services, IConfiguration configuracao)
    {
        // Falha logo na inicialização se a URL, a chave ou os modelos estiverem faltando.
        services.AddOptions<OpcoesDeIA>()
            .Bind(configuracao.GetSection(OpcoesDeIA.Secao))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(provedor =>
        {
            var ia = provedor.GetRequiredService<IOptions<OpcoesDeIA>>().Value;
            return new OpenAIClient(new ApiKeyCredential(ia.ChaveDeApi), new OpenAIClientOptions { Endpoint = new Uri(ia.UrlBase) });
        });

        // O resto do código só conhece as interfaces IEmbeddingGenerator e IChatClient do
        // Microsoft.Extensions.AI: trocar de provedor é trocar só estes registros.
        services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(provedor =>
        {
            var ia = provedor.GetRequiredService<IOptions<OpcoesDeIA>>().Value;
            return provedor.GetRequiredService<OpenAIClient>().GetEmbeddingClient(ia.ModeloDeEmbeddings).AsIEmbeddingGenerator();
        });

        services.AddSingleton<IChatClient>(provedor =>
        {
            var ia = provedor.GetRequiredService<IOptions<OpcoesDeIA>>().Value;
            return new ChatSemRaciocinio(provedor.GetRequiredService<OpenAIClient>().GetChatClient(ia.ModeloDeChat).AsIChatClient());
        });

        services.AddScoped<BuscaDeTrechos>();
        services.AddScoped<AssistenteDeConversas>();

        return services;
    }
}
