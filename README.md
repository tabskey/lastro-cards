# lastro-cards

Serviço de cartões do Lastro: consome `PropostaGerada` e emite o 1º cartão e guarda o direito da faixa (1 ou 2 cartões). Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: .NET 10 (Minimal API) com o consumidor de `PropostaGerada`, persistência em MongoDB, consulta de cartões, pedido do cartão adicional, Serilog em JSON e `/health`.

## Como rodar

```bash
dotnet run --project src/Cards.Api
curl http://localhost:5175/health
dotnet test
```

Requer o .NET 10 SDK. Os testes de concorrência usam Testcontainers (MongoDB real), então `dotnet test` precisa de Docker ou Podman rodando.

A API precisa da chave pública de desenvolvimento em `lastro/secrets/jwt-public.pem`, gerada por `lastro/scripts/dev-keys.sh` (script na branch `feat/phase-2-auth` do `lastro`).

## Persistência

MongoDB, banco `cards`, coleção `customer_cards`: um documento por cliente (`_id` = `customerId`, com `proposalId`, `maxCards`, `limitPerCard` e `cards`). Do cartão só se guardam os 4 últimos dígitos. O índice único `ux_proposalId` é criado na subida; se o Mongo estiver fora, a app sobe mesmo assim e o `/health` responde Unhealthy (ele faz ping no Mongo).

## Consumer de `PropostaGerada`

Fila de recepção criada pelo MassTransit: `PropostaGerada` (RabbitMQ). Ao receber o evento:

- **Aprovada:** grava o direito (`maxCards`, `limitPerCard`) e emite só o 1º cartão no mesmo documento. A faixa define quantos cartões o cliente pode ter (`maxCards`: 2 para score 501–1000, 1 para 101–500); o 2º é pedido depois (veja "Pedido de cartão adicional").
- **Negada:** registra só os ids no log e confirma a mensagem; nada é salvo.
- **Duplicada (mesmo `proposalId` já gravado):** registra e confirma; nenhum cartão novo.
- **Conflito (outro `proposalId` para o mesmo cliente, ou o `proposalId` já gravado em outro cliente):** lança `InconsistentProposalException`; a mensagem vai para a fila `PropostaGerada_error`, sem retry.

Uma entrega duplicada concorrente esbarra no índice único na inserção: o retry reavalia a mensagem e a trata como duplicada.

## Resiliência do consumer

Retry imediato em memória (1s, 5s, 15s), depois redelivery com atraso (1, 5 e 15 min, via plugin `rabbitmq_delayed_message_exchange`, já instalado na imagem do compose) e, esgotado tudo, a mensagem vai para `PropostaGerada_error`. Um Kill Switch protege o Mongo. Tudo configurável na seção `Resilience` (padrões do `appsettings.json`).

### O que acontece em cada falha

| Falha | O que acontece |
|---|---|
| Mongo fora do ar antes da inserção | Retry 3x (1s/5s/15s), depois redelivery 3x (1/5/15 min), depois `PropostaGerada_error` (cada redelivery repete o ciclo de retry: até 4 × 4 = 16 tentativas com os padrões). |
| Inserção gravada mas ack perdido, ou duplicata concorrente | Retry reavalia a mensagem: `Duplicate`, confirma. Nenhum cartão novo. |
| Processo cai depois da inserção e antes do ack | O broker reentrega; a reavaliação dá `Duplicate` e confirma. |
| Dado inválido (`InconsistentProposalException`, `ArgumentException`) | Vai direto para `PropostaGerada_error`, sem retry nem redelivery. |
| Kill Switch | Com 10 mensagens ou mais, se 15% falharem, o endpoint para de consumir por 1 min e depois volta. As mensagens esperam na fila. |
| Reprocessar a partir de `_error` | Pela UI do RabbitMQ: Queues → `PropostaGerada_error` → **Move messages** para a fila `PropostaGerada` (plugins shovel na imagem do RabbitMQ do repo `lastro`). Idempotente: se a gravação nunca aconteceu (ex.: Mongo fora), emite os cartões uma vez; se já aconteceu, dá `Duplicate` e confirma; dado inválido volta a falhar (`InconsistentProposalException`/`ArgumentException`). Nunca duplica cartões. |

A idempotência vem de três coisas: a inserção é um único documento atômico, o `Decide` roda antes de gravar e os índices únicos barram duplicatas.

Limitação: o filtro de exceções do Kill Switch só aceita "contar apenas estas", não "ignorar estas". Por isso dados inválidos também entram na conta dele.

### Encurtar os intervalos para uma demo

Cada variável sobrescreve um índice do array do `appsettings.json` (índices não informados mantêm o valor padrão), então defina todos:

```bash
Resilience__RetryIntervals__0=00:00:01 Resilience__RetryIntervals__1=00:00:01 Resilience__RetryIntervals__2=00:00:01 \
Resilience__RedeliveryIntervals__0=00:00:10 Resilience__RedeliveryIntervals__1=00:00:10 Resilience__RedeliveryIntervals__2=00:00:10 \
dotnet run --project src/Cards.Api
```

Para o Kill Switch: `Resilience__KillSwitchActivationThreshold`, `Resilience__KillSwitchTripThreshold` e `Resilience__KillSwitchRestartTimeout`.

## Consulta de cartões

`GET /api/v1/cartoes/{clienteId}` devolve os cartões mascarados do cliente e o limite por cartão.

```bash
curl -H "Authorization: Bearer <token do login do lastro-customers>" \
  http://localhost:5175/api/v1/cartoes/<clienteId>
```

```json
{
  "customerId": "...",
  "maxCards": 2,
  "limitPerCard": 5000.00,
  "cards": [
    { "maskedNumber": "**** **** **** 1234", "expiry": "12/31", "limit": 5000.00, "status": "Active" }
  ],
  "remainingCards": 1
}
```

- **401:** token ausente, inválido ou expirado.
- **404:** o cliente não tem cartões (proposta negada ou ainda não processada) ou o `clienteId` não é o dono do token (`sub`). Mesma resposta nos dois casos, sem corpo, para não revelar a existência de outro cliente.
- `remainingCards` = `maxCards` menos os cartões já emitidos (quantos ainda podem ser pedidos).
- O nome do titular não é devolvido de propósito (minimização, LGPD).

## Pedido de cartão adicional

`POST /api/v1/cartoes/{clienteId}` (sem corpo) emite mais um cartão, com o mesmo titular e limite do 1º.

- **201:** cartão emitido (corpo com o número mascarado, validade, limite e status).
- **409:** o cliente já tem `maxCards` cartões (`ProblemDetails`), inclusive quando dois pedidos simultâneos disputam a última vaga.
- **404:** sem cartões, ou `clienteId` diferente do `sub` do token (sem corpo). **401:** token ausente ou inválido.
- A regra é imposta por um único `UpdateOne` atômico no Mongo (`cards.length < maxCards` no filtro, `$push` no update), então pedidos concorrentes nunca passam do máximo.

## Variáveis de ambiente

| Variável | Descrição |
|---|---|
| `ConnectionStrings__Cards` | Connection string do MongoDB. Obrigatória; em desenvolvimento vem do `appsettings.Development.json`. |
| `RabbitMq__Host` | Host do RabbitMQ. Obrigatória. |
| `RabbitMq__Username` | Usuário do RabbitMQ. Obrigatória. |
| `RabbitMq__Password` | Senha do RabbitMQ. Obrigatória. |
| `Jwt__PublicKeyPath` | Caminho do PEM da chave pública que valida os tokens do `lastro-customers` (só a pública). Obrigatória na subida; em desenvolvimento vem do `appsettings.Development.json`. |

Além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`).

## Docker

`Dockerfile` multi-stage (`dotnet/sdk:10.0` para `dotnet/aspnet:10.0`), roda como usuário não-root e escuta em `8080`. A imagem não leva `appsettings.Development.json` nem segredos: toda a configuração entra por variáveis de ambiente (veja "Variáveis de ambiente").

```bash
docker build -t lastro-cards .
```

## Decisões técnicas

- **MongoDB com um documento por cliente** (`_id` = `customerId`): o direito e os cartões ficam juntos, e a inserção é um único documento atômico.
- **Idempotência sem inbox:** o `Decide` avalia o que já existe antes de gravar, e índices únicos barram duplicatas concorrentes.
- **Número do cartão:** só os 4 últimos dígitos são guardados e expostos; o gerador usa Luhn e uma fonte de dígitos injetada (`IRandomDigitSource`), testável sem aleatoriedade.
- **Kill Switch** protege o Mongo: se ele cai, o serviço para de consumir em vez de martelar a dependência.
- **Minimização (LGPD):** a resposta não traz o nome do titular, e os logs levam ids, nunca o documento.

## CI

O GitHub Actions (`.github/workflows/ci.yml`) roda em push na `main` e em PRs: `dotnet format --verify-no-changes`, `dotnet build -warnaserror` e `dotnet test` com coverlet. Falha se a cobertura de linhas ficar abaixo de 80% (todo o código conta, exceto Infrastructure e Program.cs).

Para reproduzir o gate localmente:

```bash
dotnet test /p:CollectCoverage=true
```
