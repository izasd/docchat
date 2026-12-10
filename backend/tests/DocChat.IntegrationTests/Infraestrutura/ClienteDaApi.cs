using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocChat.Api.Documentos;
using DocChat.Api.Usuarios;
using DocChat.Core.Documentos;
using DocChat.Tests.Pdf;
using Microsoft.AspNetCore.Http;

namespace DocChat.IntegrationTests.Infraestrutura;

/// <summary>Uma pessoa com conta, já autenticada no <see cref="Cliente"/>.</summary>
public record Pessoa(HttpClient Cliente, Guid Id, string Email);

/// <summary>Atalhos para os passos que quase todo teste repete: criar conta, enviar PDF, ler respostas.</summary>
internal static class ClienteDaApi
{
    public const string Senha = "senha-dos-testes-123";

    /// <summary>Bem acima do que o processamento leva nos testes (milissegundos).</summary>
    private static readonly TimeSpan LimiteDeEspera = TimeSpan.FromSeconds(30);

    /// <summary>As mesmas opções da API: nomes em camelCase e enums como texto.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static async Task<Pessoa> CriarPessoaAsync(this ApiFactory api)
    {
        var cliente = api.CreateClient();
        var email = $"{Guid.NewGuid():N}@teste.com";

        var cadastro = await cliente.PostAsJsonAsync("/api/auth/registrar", new { nome = "Pessoa de Teste", email, senha = Senha });
        await LerAsync<UsuarioResponse>(cadastro, HttpStatusCode.Created);

        var login = await LerAsync<LoginResponse>(
            await cliente.PostAsJsonAsync("/api/auth/login", new { email, senha = Senha }), HttpStatusCode.OK);

        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return new Pessoa(cliente, login.Usuario.Id, email);
    }

    /// <summary>Envia um PDF gerado na hora, com uma página para cada texto (ver <see cref="PdfDeTeste"/>).</summary>
    public static Task<HttpResponseMessage> EnviarPdfAsync(this Pessoa pessoa, string nomeArquivo, params string[] paginas) =>
        pessoa.EnviarArquivoAsync(nomeArquivo, PdfDeTeste.Criar(paginas));

    /// <summary>Envia o PDF e espera o processamento em segundo plano terminar com sucesso.</summary>
    public static async Task<DocumentoResponse> EnviarPdfProntoAsync(this Pessoa pessoa, string nomeArquivo, params string[] paginas)
    {
        var documento = await pessoa.EnviarPdfEEsperarAsync(nomeArquivo, paginas);

        if (documento.Status != StatusDocumento.Pronto)
        {
            Assert.Fail($"O documento terminou em {documento.Status}: {documento.Erro}");
        }

        return documento;
    }

    /// <summary>Envia o PDF e espera o processamento em segundo plano terminar, com sucesso ou erro.</summary>
    public static async Task<DocumentoResponse> EnviarPdfEEsperarAsync(this Pessoa pessoa, string nomeArquivo, params string[] paginas)
    {
        var enviado = await LerAsync<DocumentoResponse>(await pessoa.EnviarPdfAsync(nomeArquivo, paginas), HttpStatusCode.Accepted);
        return await pessoa.EsperarProcessamentoAsync(enviado.Id);
    }

    public static Task<DocumentoResponse> EsperarProcessamentoAsync(this Pessoa pessoa, Guid documentoId) =>
        pessoa.EsperarStatusAsync(documentoId, StatusDocumento.Pronto, StatusDocumento.Erro);

    /// <summary>Consulta o documento, como faria a tela, até ele chegar a um dos status esperados.</summary>
    public static async Task<DocumentoResponse> EsperarStatusAsync(this Pessoa pessoa, Guid documentoId, params StatusDocumento[] esperados)
    {
        var tempo = Stopwatch.StartNew();

        while (true)
        {
            var documento = await LerAsync<DocumentoResponse>(
                await pessoa.Cliente.GetAsync($"/api/documentos/{documentoId}"), HttpStatusCode.OK);

            if (esperados.Contains(documento.Status))
            {
                return documento;
            }

            if (tempo.Elapsed > LimiteDeEspera)
            {
                Assert.Fail($"O documento continua em {documento.Status} depois de {LimiteDeEspera.TotalSeconds} segundos.");
            }

            await Task.Delay(25);
        }
    }

    public static Task<HttpResponseMessage> EnviarArquivoAsync(this Pessoa pessoa, string nomeArquivo, byte[] conteudo)
    {
        var arquivo = new ByteArrayContent(conteudo);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

        var formulario = new MultipartFormDataContent { { arquivo, "arquivo", nomeArquivo } };
        return pessoa.Cliente.PostAsync("/api/documentos", formulario);
    }

    public static async Task<T> LerAsync<T>(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        await ConferirStatusAsync(resposta, esperado);
        return (await resposta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    /// <summary>Confere o status e o formato ProblemDetails (application/problem+json) do erro.</summary>
    public static async Task<HttpValidationProblemDetails> LerProblemaAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        await ConferirStatusAsync(resposta, esperado);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);

        return (await resposta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Json))!;
    }

    private static async Task ConferirStatusAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        if (resposta.StatusCode != esperado)
        {
            Assert.Fail($"Esperava {(int)esperado}, mas a API respondeu {(int)resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        }
    }
}
