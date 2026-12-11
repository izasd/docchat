using System.Text.Json;
using System.Text.Json.Serialization;
using DocChat.Api.Busca;
using DocChat.Api.Conversas;
using DocChat.Api.Documentos;
using DocChat.Api.IA;
using DocChat.Api.Usuarios;
using DocChat.Infra.Dados;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Todos os erros (validação, 401, 404, 409, 500...) saem no formato ProblemDetails (RFC 9457).
builder.Services.AddProblemDetails();

// Em Development o padrão é lançar exceção quando o corpo da requisição é inválido
// (JSON malformado, corpo vazio), o que o UseExceptionHandler transformaria em 500.
// Assim a resposta é 400 em qualquer ambiente, como já acontece em produção.
builder.Services.Configure<RouteHandlerOptions>(opcoes => opcoes.ThrowOnBadRequest = false);

// Enums saem como texto no JSON ("status": "pronto"), não como números.
builder.Services.ConfigureHttpJsonOptions(opcoes =>
    opcoes.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

// PostgreSQL com pgvector (ver Infra/Dados/ConfiguracaoDoBanco.cs).
var connectionString = builder.Configuration.GetConnectionString("DocChat")
    ?? throw new InvalidOperationException("A connection string 'DocChat' não foi configurada.");
builder.Services.AddBancoDeDados(connectionString);

// Hash de senha do ASP.NET Core Identity: PBKDF2 com HMAC-SHA512, salt aleatório e 100 mil iterações.
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

// Login com JWT (configuração na seção "Jwt").
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAutenticacaoJwt(builder.Configuration);

// Embeddings, busca por similaridade e respostas do modelo de chat (configuração na seção "IA").
builder.Services.AddIA(builder.Configuration);

// Texto, trechos e embeddings dos PDFs enviados, preparados em segundo plano.
builder.Services.AddProcessamentoDeDocumentos();

// Verificação de saúde: a API está de pé e consegue falar com o banco.
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

var app = builder.Build();

// Exceções não tratadas viram 500 e respostas de erro sem corpo (ex.: 401, rota
// inexistente) ganham um corpo ProblemDetails.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapBuscaDeTeste();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapDocumentoEndpoints();
app.MapConversaEndpoints();

// Responde 200 ("Healthy") ou 503 ("Unhealthy"), sem exigir login.
app.MapHealthChecks("/api/saude");

await app.RunAsync();
