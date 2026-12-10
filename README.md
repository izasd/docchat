# DocChat

Assistente de documentos com IA: você envia PDFs e faz perguntas em linguagem natural, e as respostas citam o documento e a página de onde a informação saiu.

> Em construção.

## Como rodar (desenvolvimento)

Requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download), Docker e uma conta gratuita na [Cloudflare](https://dash.cloudflare.com/sign-up) (a IA roda no Workers AI, que tem uma cota diária gratuita).

```bash
# 1. Banco: PostgreSQL 18 com pgvector, na porta 5435
docker compose up -d

# 2. Tabelas (instale a ferramenta uma vez: dotnet tool install --global dotnet-ef)
cd backend
dotnet ef database update --project src/DocChat.Infra --startup-project src/DocChat.Api

# 3. IA: o ID da sua conta Cloudflare e um token de API com permissão para o Workers AI.
#    Ficam nos user secrets do .NET, fora do repositório.
dotnet user-secrets set "IA:UrlBase" "https://api.cloudflare.com/client/v4/accounts/<ID_DA_CONTA>/ai/v1" --project src/DocChat.Api
dotnet user-secrets set "IA:ChaveDeApi" "<TOKEN>" --project src/DocChat.Api

# 4. API em http://localhost:5265
dotnet run --project src/DocChat.Api --launch-profile http
```

Em produção, as mesmas configurações vêm das variáveis de ambiente `IA__UrlBase` e `IA__ChaveDeApi`.

Exemplos de requisições em [`backend/src/DocChat.Api/DocChat.Api.http`](backend/src/DocChat.Api/DocChat.Api.http).

## Testes

```bash
cd backend
dotnet test
```

Os testes de integração sobem um PostgreSQL próprio em um contêiner (Testcontainers), então o Docker precisa estar rodando. Eles não chamam a IA de verdade: usam embeddings falsos e determinísticos.
