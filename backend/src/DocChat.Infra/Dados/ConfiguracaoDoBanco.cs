using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pgvector.EntityFrameworkCore;

namespace DocChat.Infra.Dados;

public static class ConfiguracaoDoBanco
{
    public static IServiceCollection AddBancoDeDados(this IServiceCollection services, string connectionString) =>
        services.AddDbContext<AppDbContext>(opcoes => Configurar(opcoes, connectionString));

    /// <summary>
    /// PostgreSQL com o suporte ao pgvector ligado (UseVector), que ensina o EF Core a gravar e
    /// ler o tipo vector e a traduzir as funções de distância para SQL. Público para que os
    /// testes criem o DbContext com a mesma configuração da API.
    /// </summary>
    public static DbContextOptionsBuilder Configurar(DbContextOptionsBuilder opcoes, string connectionString) =>
        opcoes.UseNpgsql(connectionString, npgsql => npgsql.UseVector());
}
