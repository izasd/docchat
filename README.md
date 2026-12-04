# DocChat

Assistente de documentos com IA: você envia PDFs e faz perguntas em linguagem natural, e as respostas citam o documento e a página de onde a informação saiu.

> Em construção.

## Como rodar (desenvolvimento)

Requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download) e Docker.

```bash
# 1. Banco: PostgreSQL 18 com pgvector, na porta 5435
docker compose up -d

# 2. Tabelas (instale a ferramenta uma vez: dotnet tool install --global dotnet-ef)
cd backend
dotnet ef database update --project src/DocChat.Infra --startup-project src/DocChat.Api

# 3. API em http://localhost:5265
dotnet run --project src/DocChat.Api --launch-profile http
```

Exemplos de requisições em [`backend/src/DocChat.Api/DocChat.Api.http`](backend/src/DocChat.Api/DocChat.Api.http).

## Testes

```bash
cd backend
dotnet test
```
