namespace DocChat.IntegrationTests.Infraestrutura;

/// <summary>
/// As classes de teste desta coleção compartilham a mesma API e o mesmo contêiner do PostgreSQL, e
/// rodam uma de cada vez. Cada teste cria as próprias contas, então eles não dependem uns dos outros.
/// </summary>
[CollectionDefinition(Nome)]
public class ColecaoDaApi : ICollectionFixture<ApiFactory>
{
    public const string Nome = "API com PostgreSQL";
}
