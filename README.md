# lastro-cards

Serviço de cartões do Lastro: consome `PropostaGerada` e emite os cartões da faixa (1 ou 2). Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: esqueleto .NET 10 (Minimal API) com Serilog em JSON, persistência em MongoDB e `/health`.

## Como rodar

```bash
dotnet run --project src/Cards.Api
curl http://localhost:5175/health
dotnet test
```

Requer o .NET 10 SDK.

## Persistência

MongoDB, banco `cards`, coleção `customer_cards`: um documento por cliente (`_id` = `customerId`, com `proposalId`, `maxCards`, `limitPerCard` e `cards`). Do cartão só se guardam os 4 últimos dígitos. O índice único `ux_proposalId` é criado na subida; se o Mongo estiver fora, a app sobe mesmo assim e o `/health` responde Unhealthy (ele faz ping no Mongo).

## Consumer de `PropostaGerada`

Fila de recepção criada pelo MassTransit: `PropostaGerada` (RabbitMQ). Ao receber o evento:

- **Aprovada:** grava o direito (`maxCards`, `limitPerCard`) e emite os cartões da faixa (2 para score 501–1000, 1 para 101–500) no mesmo documento.
- **Negada:** registra só os ids no log e confirma a mensagem; nada é salvo.
- **Duplicada (mesmo `proposalId` já gravado):** registra e confirma; nenhum cartão novo.
- **Conflito (outro `proposalId` para o mesmo cliente, ou o `proposalId` já gravado em outro cliente):** lança `InconsistentProposalException`; a mensagem vai para a fila `PropostaGerada_error`. Não há retry por enquanto.

Uma entrega duplicada concorrente esbarra no índice único na inserção; quando o retry existir (T-405), a nova tentativa a reavalia como duplicada.

## Variáveis de ambiente

| Variável | Descrição |
|---|---|
| `ConnectionStrings__Cards` | Connection string do MongoDB. Obrigatória; em desenvolvimento vem do `appsettings.Development.json`. |
| `RabbitMq__Host` | Host do RabbitMQ. Obrigatória. |
| `RabbitMq__Username` | Usuário do RabbitMQ. Obrigatória. |
| `RabbitMq__Password` | Senha do RabbitMQ. Obrigatória. |

Além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`).

## CI

O GitHub Actions (`.github/workflows/ci.yml`) roda em push na `main` e em PRs: `dotnet format --verify-no-changes`, `dotnet build -warnaserror` e `dotnet test` com coverlet. Falha se a cobertura de linhas ficar abaixo de 80% (todo o código conta, exceto Infrastructure e Program.cs).

Para reproduzir o gate localmente:

```bash
dotnet test /p:CollectCoverage=true
```
