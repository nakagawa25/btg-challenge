# Fase 1 — Proposta de Arquitetura (autoral)

**Desafio:** Teste Técnico — Desenvolvedor Backend (Banco KRT, time de Onboarding)

> **Nota de transparência:** todas as decisões técnicas deste documento são do autor e foram tomadas sem consultar IA.
> A IA foi usada apenas para organizar e formatar o texto. Ela não alterou nem acrescentou nenhuma decisão.
> A análise crítica e as melhorias estão em um documento separado: [Fase 2](fase2-revisao-e-melhorias.md).
>
> **Esta é a arquitetura implementada no código deste repositório.** Se a escolha fosse só minha, eu seguiria pela Fase 2, por ser a versão revisada e de melhor qualidade. Como o objetivo do teste é avaliar o meu conhecimento, implementei esta. A única alteração na implementação está na [seção 9](#9-ajuste-na-implementação-tecnologias-aws).

---

## 1. Contexto e requisitos

| Item | Enunciado |
|---|---|
| Objetivo | API para CRUD de contas de clientes |
| Dados da conta | ID, Nome do titular, CPF, Status (Ativa/Inativa) |
| Requisito 1 | Outras áreas (ex.: Fraude, Cartões) precisam saber quando uma conta é **criada, atualizada ou deletada** |
| Requisito 2 | Evitar o custo de consultas repetidas ao banco para uma conta já consultada no mesmo dia |
| Tecnologias | .NET 8, banco à escolha, Clean Code, SOLID, MVC, DDD, testes unitários, código no git |

---

## 2. Estilo arquitetural

- **Plataforma:** .NET 8, conforme o enunciado. Existem versões mais recentes, mas o requisito foi mantido.
- **Monolito**, organizado em **Clean Architecture**.
  - **Motivo:** o escopo é um CRUD de um único contexto (Contas). Microservices seriam overengineering: mais custo operacional sem ganho real para o problema.
- **CRUD síncrono** e **notificação assíncrona**, orientada a eventos.

### 2.1 Visão geral

```mermaid
flowchart LR
    Cliente["Clientes / Áreas do banco"] -->|HTTP| Web

    subgraph API["API de Contas (.NET 8 - Monolito)"]
        Web["Web / Application<br/>Controllers, Middlewares, Result Pattern"]
        Service["Service<br/>Regras de negócio"]
        Domain["Domain<br/>Entidades, Contratos"]
        Infra["Infrastructure<br/>Repositories, EF Core, Dapper"]
        Pub["Outbox Publisher<br/>Processo em segundo plano"]
        Web --> Service
        Service --> Domain
        Infra -. implementa contratos .-> Domain
        Service --> Infra
    end

    Infra --> Cache[("Redis<br/>Cache")]
    Infra --> DB[("SQL<br/>PostgreSQL / SQL Server<br/>Contas + Outbox")]
    Pub -->|"lê eventos pendentes"| DB
    Pub -->|"publica"| Broker{{"Mensageria<br/>Topic: Azure Service Bus / RabbitMQ"}}
    Broker --> Fraude["Prevenção a Fraude"]
    Broker --> Cartoes["Cartões"]
    Broker --> Outros["Outras áreas"]
    Broker -. "esgotou retries" .-> DLQ[("DLQ")]
```

---

## 3. Camadas

### 3.1 Web (ou Application)

Ponto de entrada da API.

- **Controllers**, padrão MVC.
- **Middlewares** para controles globais, principalmente o **tratamento global de exceções**.
- Espaço para **camadas extras de acesso**, se surgir a necessidade no futuro.
- **Result Pattern** para os retornos de negócio.
  - Muitas aplicações legadas tratam erros de negócio lançando `Exception`, o que tem um custo alto.
  - Uma regra de negócio que deve retornar, por exemplo, `400` é um comportamento **conhecido do negócio**, não uma exceção.
  - Por isso, regras de negócio retornam um `Result` (sucesso ou falha), e exceções ficam só para o que é realmente inesperado.
- A camada consome a camada **Service** através de handlers.

### 3.2 Domain

Core do negócio.

- **Entidades** e **contratos** (interfaces).
- Orientação a objetos com uma base comum para as entidades:
  - Interface `IEntity`.
  - Classe `BaseEntity`, que implementa `IEntity` e concentra as propriedades comuns (ex.: `Id`).

### 3.3 Infrastructure

Acesso a recursos externos: banco de dados, APIs externas, etc.

- **Repository Pattern:** implementa os contratos `IRepository` definidos no domínio.
- **RepositoryBase** (interface + implementação) com as operações básicas, reutilizáveis para qualquer tabela.
- **ORM:** Entity Framework.
  - Consultas via **LINQ**, o que deixa o código mais limpo.
  - **Dapper** com SQL escrito à mão para consultas complexas, em tabelas grandes ou quando a performance for crítica.
- **Code First** com **migrations**.
  - Padroniza o código.
  - Gera histórico das alterações do banco.
  - Coloca as mudanças de schema no processo de code review da esteira.
- **Boas práticas de EF:** por exemplo, `.AsNoTracking()` nas consultas que não precisam de change tracking.

### 3.4 Service

Camada de negócio, onde ficam as regras.

- Toda a API usa **injeção de dependência**, seguindo os princípios SOLID (especialmente a inversão de dependência).
- Consumida pela camada Web.

### 3.5 Tests

- **Testes unitários** no padrão **AAA** (Arrange, Act, Assert), para padronizar a escrita.
- **Cobertura mínima** verificada automaticamente nas esteiras de deploy (homologação e produção).
- O percentual mínimo será definido em refinamento prévio com o time.

---

## 4. Banco de dados

- **Relacional (SQL):** PostgreSQL ou SQL Server, por preferência.
- Gerenciado via EF Core Code First e migrations.

---

## 5. Notificação das demais áreas (Requisito 1)

### 5.1 Orientação a eventos

- O CRUD é **restrito e síncrono**.
- Dentro do fluxo do CRUD, a API **dispara um evento** a cada operação que precisa ser comunicada:
  - `ContaCriada`
  - `ContaAtualizada`
  - `ContaDeletada`
- **Mensageria:** a tecnologia aprovada pela empresa (Azure Service Bus, RabbitMQ...), usando um **Topic** (Azure) ou um recurso equivalente em outra cloud.
- **Desacoplamento:** a API publica a mensagem **sem saber quem a consome**. A mensagem fica disponível e cada área interessada (Fraude, Cartões, etc.) a consome.
- Com isso, os demais serviços **não precisam consultar** a API para saber que algo mudou.

### 5.2 Garantia de entrega: Outbox Pattern

**Problema.** No fluxo de criação há dois passos:

1. Salvar a conta no banco.
2. Disparar o evento `ContaCriada`.

Se uma falha ocorrer entre o passo 1 e o passo 2, a conta existe, mas o evento nunca é publicado. A área de Fraude, por exemplo, nunca saberia dessa conta, e as transações do cliente poderiam ser barradas.

**Solução:** o **Outbox Pattern**.

- Uma tabela de outbox fica **no mesmo banco de dados** da conta.
- Os dois passos acontecem juntos ou nenhum acontece.
- Isso garante que o evento seja enviado.

### 5.3 Outbox Publisher

Um processo em segundo plano, o **Outbox Publisher**, faz a publicação:

1. Lê os eventos pendentes da tabela de outbox.
2. Publica cada evento no Topic.
3. Marca o evento como publicado.

Há duas opções de onde hospedar o publisher:

| Opção | Vantagem | Desvantagem |
|---|---|---|
| **Na própria API**, como processo em segundo plano na camada de Infrastructure | Mais simples: um único deploy | Compete por poder computacional com a API na mesma instância |
| **Worker Service à parte** | Não compete por recursos com a API; escala de forma independente | Mais um componente para implantar e operar |

**Decisão para este desafio:** o publisher fica **na mesma instância da API**, pela simplicidade. Se o volume crescer, é possível extraí-lo para um Worker Service.

### 5.4 Retry e DLQ

Toda fila implementada no sistema precisa ter:

- **Política de retry.** Exemplo: **5 tentativas, a cada 15 minutos**.
- **DLQ (Dead Letter Queue)** para as mensagens que esgotarem as tentativas. A mensagem não se perde e pode ser analisada e reprocessada depois.

### 5.5 Idempotência

- Os **consumidores devem ignorar mensagens duplicadas**, para garantir a idempotência no sistema todo.
- Exemplo: o consumidor salva os IDs dos eventos já processados e descarta os repetidos.

### 5.6 Fluxo

```mermaid
sequenceDiagram
    participant C as Cliente
    participant API as API de Contas
    participant DB as Banco (Contas + Outbox)
    participant P as Outbox Publisher
    participant T as Topic (Mensageria)
    participant F as Fraude
    participant K as Cartões

    C->>API: POST /contas
    API->>DB: Salva Conta + registro na Outbox (tudo ou nada)
    API-->>C: 201 Created
    P->>DB: Lê eventos pendentes
    P->>T: Publica ContaCriada
    P->>DB: Marca evento como publicado
    T-->>F: ContaCriada
    T-->>K: ContaCriada
    Note over F,K: Consumidores ignoram EventIds já processados (idempotência)
    Note over T: Falha: retry (ex.: 5x a cada 15 min), depois DLQ
```

---

## 6. Redução de custo de consultas (Requisito 2)

### 6.1 Cache com banco em memória (Redis)

- A API **sempre consulta o cache primeiro**.
- **Cache miss:** busca no banco, grava no cache com expiração de X tempo (ex.: **até o fim do dia**) e retorna.
- **Cache hit:** retorna direto do cache, **sem consultar o banco**.
- **Invalidação:** as operações de **alteração e exclusão** apagam a entrada do cache, para nunca servir um dado antigo.

### 6.2 Fluxo

```mermaid
sequenceDiagram
    participant A as Área consumidora
    participant API as API de Contas
    participant R as Redis
    participant DB as Banco

    A->>API: GET /contas/{id}
    API->>R: Busca conta no cache
    alt Cache hit
        R-->>API: Conta
    else Cache miss
        API->>DB: Consulta conta
        DB-->>API: Conta
        API->>R: Grava no cache (expira no fim do dia)
    end
    API-->>A: 200 OK

    Note over API,R: PUT / DELETE removem a chave da conta no cache
```

---

## 7. Segurança da informação

Não consta no enunciado, mas é essencial em um banco:

- **Controle de acesso** e **perfilamento** de quem pode consultar e alterar contas.
- **Segurança na infraestrutura** da aplicação como barreira adicional.
- **Proteções** contra força bruta, DDoS, etc.

---

## 8. Resumo das decisões

| Tema | Decisão | Motivo |
|---|---|---|
| Plataforma | .NET 8 | Requisito do enunciado |
| Estilo | Monolito + Clean Architecture | Escopo pequeno; evita overengineering |
| Camadas | Web, Domain, Infrastructure, Service, Tests | Separação de responsabilidades |
| Erros de negócio | Result Pattern | Erro de negócio não é exceção; evita o custo de exceções |
| Erros inesperados | Middleware global de exceção | Tratamento centralizado |
| Entidades | `IEntity` + `BaseEntity` | Reuso de propriedades comuns (`Id`) |
| Acesso a dados | Repository + RepositoryBase | Contratos no domínio; operações comuns reutilizadas |
| ORM | EF Core (LINQ) + Dapper quando crítico | Código limpo com opção de performance |
| Schema | Code First + Migrations | Histórico e revisão na esteira |
| Banco | PostgreSQL ou SQL Server | Relacional, preferência |
| Notificação | Eventos em Topic (Service Bus / RabbitMQ) | Desacoplamento; publisher não conhece consumidores |
| Garantia de entrega | Outbox Pattern | Atomicidade entre salvar a conta e o evento |
| Publicação | Outbox Publisher em segundo plano, na mesma instância da API | Simplicidade; pode virar um Worker Service se o volume crescer |
| Falhas | Retry (ex.: 5x a cada 15 min) + DLQ em toda fila | Nenhuma mensagem se perde; reprocessamento possível |
| Duplicidade | Consumidores idempotentes (ID do evento) | Mensagens repetidas não geram efeito duplicado |
| Custo de consulta | Cache Redis, TTL até o fim do dia | Evita idas repetidas ao banco no mesmo dia |
| Consistência do cache | Invalidação em update/delete | Nunca servir dado desatualizado |
| Testes | Unitários, AAA, gate de cobertura | Padronização e qualidade na esteira |
| Segurança | Controle de acesso, perfilamento, proteções de infra | Contexto bancário |

---

## 9. Ajuste na implementação: tecnologias AWS

O enunciado cita que **"a AWS cobra por consulta ao banco de dados"**. Por isso, na implementação, as tecnologias genéricas desta proposta foram concretizadas em serviços AWS. Esse é o **único ajuste** em relação às decisões acima.

| Decisão da Fase 1 | Implementação na AWS | Ambiente local |
|---|---|---|
| Mensageria com Topic (Azure Service Bus / RabbitMQ) | **Amazon SNS** (tópico `krt-account-events`) com **uma fila Amazon SQS por área** | LocalStack |
| DLQ + retry (5x a cada 15 min) em toda fila | SQS com `VisibilityTimeout = 900s` e `RedrivePolicy` (`maxReceiveCount = 5`) para a DLQ | LocalStack |
| Cache em memória (Redis) | **Amazon ElastiCache for Redis** | Redis em Docker |
| SQL (PostgreSQL ou SQL Server) | **Amazon RDS for PostgreSQL** | PostgreSQL em Docker |

O código já está preparado para a AWS (SDK oficial, região `sa-east-1`, credenciais pela IAM Role), mas não depende de uma conta AWS para rodar localmente. Detalhes no [README](../README.md#infraestrutura-aws).
