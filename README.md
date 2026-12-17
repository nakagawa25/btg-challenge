<div align="center">

# KRT Onboarding — API de Contas

**API de CRUD de contas do Banco KRT, com notificação por eventos e cache para reduzir o custo de consultas**

[![CI](https://github.com/nakagawa25/btg-challenge/actions/workflows/ci.yml/badge.svg)](https://github.com/nakagawa25/btg-challenge/actions/workflows/ci.yml)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/RDS-PostgreSQL-4169E1?logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/ElastiCache-Redis-DC382D?logo=redis&logoColor=white)
![AWS](https://img.shields.io/badge/AWS-SNS%20%2B%20SQS-FF9900?logo=amazonaws&logoColor=white)
![Tests](https://img.shields.io/badge/testes-60%20passando-2EA44F)
![Coverage](https://img.shields.io/badge/cobertura-~75%25-2EA44F)

</div>

API do time de **Onboarding do Banco KRT** para gerenciar as contas dos clientes, com CRUD completo. Toda criação, atualização ou exclusão de conta é **comunicada às demais áreas do banco**, como Prevenção a Fraude e Cartões, por eventos. As leituras repetidas de uma mesma conta no mesmo dia **não voltam ao banco de dados**.

<p align="center">
  <img src="docs/images/arquitetura.svg" alt="Esboço da arquitetura" width="100%"/>
</p>

---

> ### Sobre as duas fases deste desafio
>
> Este desafio foi feito em duas etapas, documentadas em `docs/`:
>
> | Fase | Documento | Autoria |
> |---|---|---|
> | **Fase 1** | [Arquitetura proposta](docs/fase1-arquitetura-proposta.md) | **Minha**, sem uso de IA nas decisões |
> | **Fase 2** | [Revisão e melhorias](docs/fase2-revisao-e-melhorias.md) | Revisão crítica da Fase 1 feita por IA, a meu pedido |
>
> **Este código implementa a Fase 1.** Se a escolha fosse só minha, eu seguiria pela **Fase 2**, por ser a versão revisada e de melhor qualidade. Como a proposta do teste é avaliar **o meu conhecimento**, implementei a arquitetura que eu mesmo desenhei.
>
> A única alteração em relação à Fase 1 foi usar **tecnologias AWS** (SNS/SQS, ElastiCache e RDS), porque o próprio enunciado cita a AWS. O código já está preparado para rodar na AWS e, localmente, usa o LocalStack.
>
> As limitações conhecidas desta versão estão listadas em [Limitações conhecidas](#limitações-conhecidas-e-próximos-passos).

---

## Sumário

- [Como cada requisito foi atendido](#como-cada-requisito-foi-atendido)
- [Arquitetura](#arquitetura)
- [Como executar](#como-executar)
- [Endpoints](#endpoints)
- [Eventos publicados](#eventos-publicados)
- [Cache: redução de custo](#cache-redução-de-custo)
- [Outbox, retry e DLQ](#outbox-retry-e-dlq)
- [Testes](#testes)
- [Infraestrutura AWS](#infraestrutura-aws)
- [Boas práticas aplicadas](#boas-práticas-aplicadas)
- [Estrutura do projeto](#estrutura-do-projeto)
- [Fluxo de branches e commits](#fluxo-de-branches-e-commits)
- [Limitações conhecidas e próximos passos](#limitações-conhecidas-e-próximos-passos)

---

## Como cada requisito foi atendido

| Requisito do enunciado | Solução | Onde está |
|---|---|---|
| CRUD de conta (ID, Nome do titular, CPF, Status Ativa/Inativa) | API REST com controllers MVC; CPF validado pelos dígitos verificadores e único no banco | [`AccountsController`](src/KRT.Onboarding.Web/Controllers/AccountsController.cs), [`AccountService`](src/KRT.Onboarding.Service/Accounts/AccountService.cs) |
| Outras áreas precisam saber quando uma conta é criada, atualizada ou deletada | Eventos `AccountCreatedEvent`, `AccountUpdatedEvent` e `AccountDeletedEvent` publicados em um **tópico SNS**; cada área assina a sua **fila SQS** | [`Accounts/Events`](src/KRT.Onboarding.Domain/Accounts/Events), [`SnsMessagePublisher`](src/KRT.Onboarding.Infrastructure/Messaging/SnsMessagePublisher.cs) |
| Garantia de que o evento não se perde | **Outbox Pattern**: a conta e o evento são gravados na mesma transação; um **Outbox Publisher** em segundo plano publica depois | [`EventOutbox`](src/KRT.Onboarding.Infrastructure/Outbox/EventOutbox.cs), [`OutboxProcessor`](src/KRT.Onboarding.Infrastructure/Outbox/OutboxProcessor.cs) |
| Falhas de entrega | **Retry (5 tentativas a cada 15 min) + DLQ** no outbox e em todas as filas SQS | [`OutboxSettings`](src/KRT.Onboarding.Infrastructure/Outbox/OutboxSettings.cs), [`init-aws.sh`](infra/localstack/init-aws.sh) |
| Evitar consultas repetidas da mesma conta no mesmo dia | **Cache-aside em Redis** com expiração **até o fim do dia** (horário de Brasília) e invalidação no update e no delete | [`AccountService.GetByIdAsync`](src/KRT.Onboarding.Service/Accounts/AccountService.cs), [`CacheExpirationPolicy`](src/KRT.Onboarding.Service/Caching/CacheExpirationPolicy.cs) |
| .NET 8, Clean Code, SOLID, MVC, DDD | Ver [Boas práticas aplicadas](#boas-práticas-aplicadas) | — |
| Testes unitários | 60 testes no padrão **AAA**, com gate de cobertura no CI | [`tests/`](tests/KRT.Onboarding.Tests), [`ci.yml`](.github/workflows/ci.yml) |

---

## Arquitetura

Um **monolito em Clean Architecture**. O escopo é um único contexto (Contas), e microservices aqui seriam overengineering.

```mermaid
flowchart LR
    Areas["Clientes / Áreas do banco"] -->|HTTP| Web

    subgraph API["KRT.Onboarding (.NET 8)"]
        Web["Web<br/>Controllers MVC · Middleware · Result → ProblemDetails"]
        Service["Service<br/>Regras de negócio · Validação · Cache"]
        Domain["Domain<br/>Entidades · Eventos · Contratos"]
        Infra["Infrastructure<br/>EF Core · Repositories · Outbox · Redis · SNS"]
        Publisher["Outbox Publisher<br/>BackgroundService"]
        Web --> Service --> Domain
        Infra -. implementa contratos .-> Domain
    end

    Infra --> Redis[("ElastiCache<br/>Redis")]
    Infra --> DB[("RDS PostgreSQL<br/>Accounts + OutboxMessages")]
    Publisher -->|lê pendentes| DB
    Publisher -->|publica| SNS{{"SNS<br/>krt-account-events"}}
    SNS --> Q1["SQS fraud-prevention"] --> Fraude["Prevenção a Fraude"]
    SNS --> Q2["SQS cards"] --> Cartoes["Cartões"]
    Q1 -. 5 falhas .-> DLQ1[("DLQ")]
    Q2 -. 5 falhas .-> DLQ2[("DLQ")]
```

### Camadas

| Projeto | Responsabilidade | Referencia |
|---|---|---|
| `KRT.Onboarding.Domain` | Entidades (`IEntity`, `BaseEntity`, `Account`), eventos de integração, Result Pattern e **contratos** (`IRepository`, `IAccountRepository`, `IUnitOfWork`, `IEventOutbox`, `ICacheService`) | nada |
| `KRT.Onboarding.Service` | Regras de negócio, validação (CPF, nome, status), política de cache e DTOs | Domain |
| `KRT.Onboarding.Infrastructure` | EF Core (Code First + migrations), `RepositoryBase`, Unit of Work, Outbox, publisher SNS e cache Redis | Domain |
| `KRT.Onboarding.Web` | Controllers, middleware global de exceções, rate limiting, Swagger e composição da injeção de dependência | Service, Infrastructure |
| `KRT.Onboarding.Tests` | Testes unitários (AAA) | todos |

O Domain não depende de ninguém. A Infrastructure implementa os contratos do Domain, e a Web só referencia a Infrastructure para registrar a injeção de dependência.

### Fluxo de escrita (criação)

```mermaid
sequenceDiagram
    participant C as Cliente
    participant W as Web
    participant S as AccountService
    participant DB as PostgreSQL
    participant P as Outbox Publisher
    participant SNS as SNS
    participant Q as SQS (Fraude, Cartões)

    C->>W: POST /api/accounts
    W->>S: CreateAsync
    S->>S: Valida nome e CPF, verifica duplicidade
    S->>DB: INSERT Accounts + INSERT OutboxMessages (uma transação)
    W-->>C: 201 Created
    loop a cada 5s
        P->>DB: Mensagens pendentes
        P->>SNS: Publish (EventType, EventId)
        P->>DB: ProcessedAt = agora
    end
    SNS-->>Q: Fan-out para cada fila
```

### Fluxo de leitura (cache)

```mermaid
sequenceDiagram
    participant A as Área consumidora
    participant S as AccountService
    participant R as Redis
    participant DB as PostgreSQL

    A->>S: GET /api/accounts/{id}
    S->>R: accounts:{id}
    alt hit
        R-->>S: conta
    else miss
        S->>DB: SELECT (AsNoTracking)
        S->>R: SET com TTL até 23:59:59 (America/Sao_Paulo)
    end
    S-->>A: 200 OK
    Note over S,R: PUT e DELETE removem a chave depois do commit
```

---

## Como executar

### Pré-requisitos

- [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker](https://www.docker.com/) com Docker Compose

### Opção 1 — Tudo em Docker (recomendado)

```bash
docker compose up -d --build
```

| Serviço | Endereço | Equivalente na AWS |
|---|---|---|
| API + Swagger | http://localhost:8080/swagger | ECS Fargate |
| PostgreSQL | `localhost:5433` (usuário/senha `krt` / `krt_local_password`) | RDS for PostgreSQL |
| Redis | `localhost:6379` | ElastiCache for Redis |
| LocalStack (SNS + SQS) | `localhost:4566` | SNS + SQS |

As migrations são aplicadas automaticamente na subida (somente em `Development`). O LocalStack cria o tópico, as filas e as DLQs pelo script [`infra/localstack/init-aws.sh`](infra/localstack/init-aws.sh).

### Opção 2 — API pelo `dotnet run` e dependências em Docker

```bash
docker compose up -d postgres redis localstack
dotnet run --project src/KRT.Onboarding.Web
```

A API sobe em http://localhost:5080/swagger. As credenciais AWS de teste do LocalStack já estão no `launchSettings.json`.

### Conferindo os eventos nas filas

Depois de criar uma conta:

```bash
docker compose exec localstack awslocal sqs receive-message \
  --region sa-east-1 \
  --queue-url http://localhost:4566/000000000000/fraud-prevention-account-events
```

---

## Endpoints

Base: `/api/accounts`. Enums trafegam como texto (`"Active"`, `"Inactive"`).

| Método | Rota | Descrição | Sucesso | Erros |
|---|---|---|---|---|
| `POST` | `/api/accounts` | Abre uma conta (sempre como `Active`) | `201` + `Location` | `400`, `409` |
| `GET` | `/api/accounts/{id}` | Busca uma conta (com cache) | `200` | `404` |
| `GET` | `/api/accounts?page=1&pageSize=20` | Lista paginada (máx. 100 por página) | `200` | `400` |
| `PUT` | `/api/accounts/{id}` | Atualiza nome do titular e status | `200` | `400`, `404` |
| `DELETE` | `/api/accounts/{id}` | Exclui a conta | `204` | `404` |

Todas as rotas têm **rate limiting por IP** (100 requisições por minuto, configurável) e respondem `429` quando o limite é excedido.

### Exemplos

```bash
# Criar
curl -X POST http://localhost:8080/api/accounts \
  -H "Content-Type: application/json" \
  -d '{"holderName":"Maria Silva","cpf":"529.982.247-25"}'

# Atualizar
curl -X PUT http://localhost:8080/api/accounts/{id} \
  -H "Content-Type: application/json" \
  -d '{"holderName":"Maria Souza","status":"Inactive"}'
```

```json
{
  "id": "bd2913a6-c93e-4aa7-b97b-bcfaea7acbbb",
  "holderName": "Maria Silva",
  "cpf": "52998224725",
  "status": "Active",
  "createdAt": "2026-12-16T20:15:47.088215+00:00",
  "updatedAt": null
}
```

### Regras de negócio

- **CPF:** aceita formatado ou só dígitos, é armazenado só com dígitos, validado pelos dígitos verificadores e **único**.
- **CPF imutável:** ele identifica o titular, então o `PUT` altera apenas o nome e o status.
- **Nome do titular:** entre 3 e 150 caracteres. Espaços nas pontas são removidos.

### Formato de erro

Erros de negócio vêm do **Result Pattern**, sem exceções, e são devolvidos como **Problem Details (RFC 7807)**, com um `code` estável que o cliente pode tratar:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "An account with this CPF already exists.",
  "code": "Account.CpfAlreadyRegistered",
  "traceId": "00-4772cea0116d9fb151836513225f87b5-8cb62c095286e1c3-00"
}
```

Erros inesperados são capturados pelo [`ExceptionHandlingMiddleware`](src/KRT.Onboarding.Web/Middlewares/ExceptionHandlingMiddleware.cs) e retornam `500` sem expor detalhes internos.

---

## Eventos publicados

| Evento | Quando |
|---|---|
| `AccountCreatedEvent` | Conta criada |
| `AccountUpdatedEvent` | Nome ou status alterado |
| `AccountDeletedEvent` | Conta excluída (leva o último estado da conta) |

Os eventos são publicados no tópico SNS `krt-account-events`, com os atributos de mensagem `EventType` (permite filtro por assinatura) e `EventId`. Corpo da mensagem:

```json
{
  "eventId": "ca64bded-8ab6-4584-ab7a-e65b7bbfec61",
  "eventType": "AccountCreatedEvent",
  "occurredAt": "2026-12-16T20:16:35.2158881+00:00",
  "accountId": "b65eb672-4c08-417a-b2cf-fd76aa5690f0",
  "holderName": "Joao Pereira",
  "cpf": "11144477735",
  "status": "Active"
}
```

- **Desacoplamento:** a API não conhece os consumidores. Para uma nova área receber os eventos, basta assinar uma nova fila SQS no tópico, sem nenhuma mudança no código.
- **Idempotência (responsabilidade do consumidor):** a entrega é *at-least-once*. Cada consumidor deve guardar os `eventId` já processados e descartar os repetidos.

---

## Cache: redução de custo

O enunciado pede para evitar consultas repetidas ao banco para uma conta que já foi consultada no mesmo dia.

- **Estratégia:** cache-aside em Redis. O `GET /api/accounts/{id}` consulta o cache primeiro; no *miss*, lê o banco com `AsNoTracking()` e grava no cache.
- **Expiração:** **até o fim do dia** no fuso `America/Sao_Paulo` (configurável em `Cache:TimeZoneId`), calculada com `TimeProvider` para ser testável.
- **Consistência:** `PUT` e `DELETE` removem a chave **depois do commit**. A próxima leitura busca o dado atualizado.
- **Compartilhado:** o Redis é único para todas as instâncias da API, então uma invalidação vale para todas.

---

## Outbox, retry e DLQ

```mermaid
stateDiagram-v2
    [*] --> Pending: gravado com a conta (mesma transação)
    Pending --> Processed: publicado no SNS
    Pending --> RetryScheduled: falha (Attempts++)
    RetryScheduled --> Pending: após 15 min
    RetryScheduled --> DeadLettered: 5ª falha
    Processed --> [*]
    DeadLettered --> [*]: análise manual
```

- **Atomicidade:** a conta e a mensagem do outbox são salvas no mesmo `SaveChanges`, que é uma transação única. Se uma falhar, nenhuma é gravada.
- **Outbox Publisher:** um `BackgroundService` **dentro da API** (mais simples para este escopo). Ele pode ir para um Worker Service separado: basta desligar `Outbox:PublisherEnabled` na API e hospedar o mesmo `OutboxProcessor` no worker.
- **Retry no outbox:** `MaxAttempts = 5` e `RetryInterval = 15 min` (configuráveis). Depois da 5ª falha, a mensagem é marcada com `DeadLetteredAt` e um log `Critical` é emitido.
- **Retry e DLQ nas filas:** cada fila SQS tem `VisibilityTimeout = 900s` (nova tentativa a cada 15 min) e `RedrivePolicy` com `maxReceiveCount = 5` para a sua DLQ.
- **Índice parcial:** o índice `IX_OutboxMessages_Pending` cobre só as mensagens pendentes, então a consulta do publisher continua barata mesmo com a tabela grande.

---

## Testes

```bash
dotnet test
```

Com cobertura (as migrations geradas são excluídas):

```bash
dotnet test --settings coverlet.runsettings --collect:"XPlat Code Coverage"
```

**60 testes unitários** no padrão **AAA** (Arrange, Act, Assert), com xUnit, NSubstitute, `FakeTimeProvider` e EF Core InMemory. Cobertura de linhas: **~75%** no total e **~91%** na camada Service.

| Área | O que é verificado |
|---|---|
| Domain | Criação e atualização da conta, invariantes do `Result` |
| Service | Todas as regras do CRUD: validação, duplicidade, cache hit/miss, TTL até o fim do dia, ordem "salva → invalida cache", eventos gerados |
| Validação | CPF válido/inválido, formatação, dígitos repetidos |
| Infrastructure | Outbox: publicação, retry em 15 min, *dead-letter* na 5ª falha; payload do evento; repositório; auditoria (`CreatedAt`/`UpdatedAt`); cache |
| Web | Mapeamento de `Result` para HTTP/ProblemDetails; middleware de exceções |

O pipeline de CI ([`ci.yml`](.github/workflows/ci.yml)) compila, testa e **falha abaixo de 70% de cobertura**. O percentual mínimo é uma decisão do time, refinada antes de cada entrega.

---

## Infraestrutura AWS

O código já está preparado para a AWS. Localmente, as mesmas APIs são atendidas pelo LocalStack.

| Componente | AWS | Configuração |
|---|---|---|
| API | ECS Fargate atrás de um ALB + AWS WAF | imagem do [`Dockerfile`](src/KRT.Onboarding.Web/Dockerfile) (usuário não-root) |
| Banco | RDS for PostgreSQL | `ConnectionStrings__Onboarding` (via Secrets Manager) |
| Cache | ElastiCache for Redis | `ConnectionStrings__Redis` |
| Eventos | SNS `krt-account-events` + SQS por área com DLQ | `Messaging__AccountEventsTopicArn` |
| Credenciais | IAM Role da task (`sns:Publish`), sem chaves no código | cadeia padrão de credenciais do AWS SDK |
| Região | `sa-east-1` (São Paulo) | `AWS__Region` |

Fora do ambiente local, `AWS:ServiceURL` não é informado e o SDK usa os endpoints reais da AWS. As migrations não rodam na subida (`Database:ApplyMigrationsOnStartup = false`): em produção elas são aplicadas pela esteira.

---

## Boas práticas aplicadas

### SOLID

- **S — Responsabilidade única:** o `OutboxPublisherService` só agenda (loop e timer) e o `OutboxProcessor` só publica. O `AccountService` só tem regras de negócio, sem detalhes de EF, Redis ou SNS.
- **O — Aberto/fechado:** uma nova área consumidora assina o tópico sem mudar a API. Um novo broker é uma nova implementação de `IMessagePublisher`.
- **L — Substituição de Liskov:** `AccountRepository` substitui `IRepository<Account>` sem mudar o comportamento esperado.
- **I — Segregação de interfaces:** contratos pequenos e específicos (`IUnitOfWork`, `IEventOutbox`, `ICacheService`).
- **D — Inversão de dependência:** o Service depende de contratos do Domain. A Infrastructure os implementa e a Web compõe tudo por injeção de dependência.

### MVC

Controllers no padrão MVC (`AccountsController`). Os *models* são os DTOs de request e response, e a *view* é a representação JSON.

### DDD

- Linguagem do negócio nos nomes: `Account`, `HolderName`, `AccountStatus`, `AccountCreatedEvent`.
- Contratos de repositório no domínio.
- Entidade com estado encapsulado (setters privados).
- Eventos que representam fatos do negócio.

### Clean Code

- Nomes descritivos e código em inglês.
- Métodos curtos.
- `TreatWarningsAsErrors` com os analisadores `latest-recommended`.
- `.editorconfig` com padrão de estilo.
- *Central Package Management* (`Directory.Packages.props`).
- Logs de alta performance com `LoggerMessage`.
- Sem números mágicos: as regras ficam em `AccountRules` e as configurações em classes `*Settings`.

### Result Pattern

Um erro de negócio é algo **esperado**, não uma exceção: é devolvido como `Result`. Exceções ficam para o que é realmente inesperado e são tratadas em um único ponto, o middleware.

### Segurança

- Rate limiting nativo por IP contra força bruta e excesso de requisições.
- O CPF nunca é escrito nos logs.
- Respostas `500` sem detalhes internos.
- Container rodando como usuário não-root.
- Segredos fora do código (variáveis de ambiente / Secrets Manager).

---

## Estrutura do projeto

```
├── src/
│   ├── KRT.Onboarding.Domain/          Entidades, eventos, Result Pattern, contratos
│   ├── KRT.Onboarding.Service/         Regras de negócio, validação, política de cache
│   ├── KRT.Onboarding.Infrastructure/  EF Core, migrations, repositórios, outbox, SNS, Redis
│   └── KRT.Onboarding.Web/             Controllers, middleware, Program, Dockerfile
├── tests/
│   └── KRT.Onboarding.Tests/           Testes unitários (Domain, Service, Infrastructure, Web)
├── infra/localstack/init-aws.sh        Tópico SNS, filas SQS e DLQs (espelha a AWS)
├── docs/                               Fase 1 (minha arquitetura) e Fase 2 (revisão)
├── docker-compose.yml                  Ambiente local completo
└── .github/workflows/ci.yml            Build, testes e gate de cobertura
```

### Comandos úteis

```bash
# Nova migration
dotnet tool restore
dotnet ef migrations add <Nome> --project src/KRT.Onboarding.Infrastructure --startup-project src/KRT.Onboarding.Web --output-dir Persistence/Migrations

# Derrubar o ambiente local
docker compose down
```

---

## Fluxo de branches e commits

O repositório segue o **Git Flow**, com uma branch por ambiente:

```mermaid
%%{init: { 'gitGraph': { 'mainBranchName': 'master' } } }%%
gitGraph
    commit id: "chore: setup"
    branch develop
    branch feature/domain
    commit id: "feat(domain)"
    checkout develop
    merge feature/domain
    branch feature/service
    commit id: "feat(service)"
    checkout develop
    merge feature/service
    commit id: "..."
    branch homolog
    checkout homolog
    merge develop id: "release v1.0.0"
    checkout master
    merge homolog tag: "v1.0.0"
```

| Branch | Ambiente | Recebe código de |
|---|---|---|
| `master` | Produção | `homolog`, depois de validado (com tag de versão) |
| `homolog` | Homologação | `develop`, a cada release candidata |
| `develop` | Integração / desenvolvimento | `feature/*`, `fix/*`, `docs/*` via merge `--no-ff` |

- **Commits:** padrão [Conventional Commits](https://www.conventionalcommits.org/) (`feat`, `fix`, `test`, `docs`, `build`, `ci`, `chore`), com escopo por camada, por exemplo `feat(service): ...`.
- **CI:** o pipeline roda em todo push para `develop`, `homolog` e `master` e em pull requests.

---

## Limitações conhecidas e próximos passos

Esta versão segue fielmente a minha proposta da Fase 1. A [revisão da Fase 2](docs/fase2-revisao-e-melhorias.md) apontou os pontos abaixo, e eles seriam os próximos passos:

| Limitação desta versão | Melhoria proposta (Fase 2) |
|---|---|
| Com várias instâncias da API, cada uma roda seu publisher e o mesmo evento pode ser publicado em duplicidade (os consumidores são idempotentes) | `SELECT ... FOR UPDATE SKIP LOCKED` para dividir as mensagens entre as instâncias (seção 4.3) |
| Retry com intervalo fixo de 15 min: uma falha passageira atrasa o evento | Backoff exponencial com jitter, e erro permanente direto para a DLQ (seção 4.4) |
| Sem chave de ordenação: `Updated` pode chegar antes de `Created` | SNS/SQS FIFO com `MessageGroupId = AccountId` e versão do agregado (seção 4.4) |
| Todas as chaves de cache expiram juntas à meia-noite | TTL com jitter e proteção contra *stampede* (seção 4.6) |
| Se o Redis cair, a leitura falha | Fallback para o banco com circuit breaker (seção 4.6) |
| `DELETE` físico | Exclusão lógica, por retenção regulatória e auditoria (seção 4.8) |
| Sem autenticação na aplicação | OAuth2/JWT (Amazon Cognito) com escopos por área (seção 4.10) |
| Camada Service com as regras e domínio mais simples | Camada Application com casos de uso e um agregado `Account` com value object `Cpf` (seções 4.1 e 4.2) |
| Sem observabilidade estruturada | OpenTelemetry, health checks e métricas de outbox e cache (seção 4.11) |

---

## Documentação

- [Fase 1 — Arquitetura proposta (autoral)](docs/fase1-arquitetura-proposta.md)
- [Fase 2 — Revisão e melhorias](docs/fase2-revisao-e-melhorias.md)
