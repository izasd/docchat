using DocChat.Infra.Dados;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;

namespace DocChat.IntegrationTests.Infraestrutura;

/// <summary>
/// Sobe a API inteira em memória (TestServer) ligada a um PostgreSQL com pgvector de verdade, num
/// contêiner Docker criado pelo Testcontainers no início dos testes e descartado no fim. Só a API
/// de IA é trocada, pelo <see cref="EmbeddingsDeTeste"/> e pelo <see cref="ChatDeTeste"/>.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>A mesma imagem do docker-compose.yml.</summary>
    public const string ImagemDoBanco = "pgvector/pgvector:0.8.7-pg18";

    private readonly PostgreSqlContainer _banco = new PostgreSqlBuilder(ImagemDoBanco).Build();

    public EmbeddingsDeTeste Embeddings { get; } = new();

    public ChatDeTeste Chat { get; } = new();

    public string ConnectionString => _banco.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _banco.StartAsync();

        await using var db = CriarDbContext();
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _banco.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Produção, para não depender do appsettings.Development.json nem dos user secrets.
        builder.UseEnvironment(Environments.Production);
        builder.UseSetting("ConnectionStrings:DocChat", ConnectionString);
        builder.UseSetting("Jwt:Chave", "chave-dos-testes-de-integracao-com-mais-de-32-caracteres");

        // Valores só para passar na validação da inicialização: nenhuma chamada chega a essa URL.
        builder.UseSetting("IA:UrlBase", "https://ia.invalid/v1");
        builder.UseSetting("IA:ChaveDeApi", "chave-dos-testes");

        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IEmbeddingGenerator<string, Embedding<float>>>(Embeddings));
            services.Replace(ServiceDescriptor.Singleton<IChatClient>(Chat));
        });
    }

    /// <summary>Acesso direto ao banco, para preparar cenários e conferir o que a API gravou.</summary>
    public AppDbContext CriarDbContext()
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>();
        ConfiguracaoDoBanco.Configurar(opcoes, ConnectionString);
        return new AppDbContext(opcoes.Options);
    }
}
