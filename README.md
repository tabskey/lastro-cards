# lastro-cards

Serviço de cartões do Lastro: consome `PropostaGerada` e emite os cartões da faixa (1 ou 2). Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: esqueleto .NET 10 (Minimal API) com Serilog em JSON e `/health`.

## Como rodar

```bash
dotnet run --project src/Cards.Api
curl http://localhost:5175/health
dotnet test
```

Requer o .NET 10 SDK.

## Variáveis de ambiente

Nenhuma além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`).

## CI

O GitHub Actions (`.github/workflows/ci.yml`) roda em push na `main` e em PRs: `dotnet format --verify-no-changes`, `dotnet build -warnaserror` e `dotnet test` com coverlet. Falha se a cobertura de linhas ficar abaixo de 80% (todo o código conta, exceto Infrastructure e Program.cs).

Para reproduzir o gate localmente:

```bash
dotnet test /p:CollectCoverage=true
```
