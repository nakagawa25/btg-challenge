# Fase 2 — Revisão da Arquitetura e Melhorias (análise por IA)

> Este documento foi gerado por IA, a pedido do autor, **depois** que a [Fase 1](fase1-arquitetura-proposta.md) estava concluída.
> Ele avalia as decisões da Fase 1, propõe melhorias e apresenta uma arquitetura revisada.
>
> **Status no código:** o repositório implementa a **Fase 1**, porque o objetivo do teste é avaliar o conhecimento do autor. Desta revisão, só a seção **4.5 (alinhamento com a AWS)** foi aplicada. As demais melhorias são o roadmap, listado no [README](../README.md#limitações-conhecidas-e-próximos-passos).

---

## 1. Resumo executivo

**Nota: 7,4 / 10.**

A proposta acerta o que o desafio mais quer avaliar:

- Eventos com publish/subscribe para avisar as outras áreas.
- **Outbox Pattern completo:** gravação atômica + **Outbox Publisher** em segundo plano.
- **Retry + DLQ** em toda fila.
- **Consumidores idempotentes.**
- **Cache-aside com invalidação** para reduzir o custo de leitura.

A maioria dos candidatos para em "publico uma mensagem depois de salvar". Descrever o ciclo completo (outbox, publisher, retry, DLQ e idempotência) é um diferencial claro.

A nota é puxada para baixo por três pontos:

1. **Modelagem DDD rasa.** O domínio é técnico (`IEntity`, `BaseEntity`) e as regras ficam em uma camada "Service". Isso tende a gerar um domínio anêmico.
2. **Camadas da Clean Architecture com nomes e responsabilidades misturados** (Web = Application, e Service separado).
3. **Lacunas operacionais:**
   - O publisher dentro da API, com várias instâncias, pode publicar em duplicidade.
   - A política de retry tem intervalo fixo e longo.
   - Ordenação de eventos e semântica do delete não foram tratadas.
   - Observabilidade não foi citada.
   - A segurança ficou genérica.
   - A cloud não está alinhada ao enunciado, que cita AWS.

---

## 2. Avaliação por critério

| Critério | Peso | Nota | Comentário |
|---|---:|---:|---|
| Atendimento ao enunciado | 15% | 9,0 | Os dois requisitos foram respondidos com as soluções certas |
| Mensageria e eventos | 20% | 9,0 | Pub/sub, outbox com publisher, retry, DLQ e idempotência. Faltaram a ordenação, o contrato do evento e a concorrência entre publishers |
| Cache e custo | 15% | 8,0 | Cache-aside e invalidação corretos. Faltaram o stampede à meia-noite, o fallback e a métrica de hit |
| Camadas, Clean Architecture e SOLID | 15% | 6,5 | Ideia certa, mas a nomenclatura e o papel de Application/Service estão confusos e a regra de dependência não foi explicitada |
| DDD e modelagem | 10% | 5,0 | Sem agregado, value object (CPF), invariantes ou eventos de domínio |
| Persistência e dados | 10% | 7,0 | EF, migrations e AsNoTracking corretos. RepositoryBase genérico e Dapper são questionáveis; faltam unicidade do CPF e concorrência |
| Segurança | 5% | 6,0 | Boa intenção, mas genérica: faltam AuthN/AuthZ concretos e LGPD sobre o CPF |
| Observabilidade e operação | 5% | 4,0 | Retry e DLQ contam a favor; logs, tracing, métricas e health checks não foram citados |
| Testes | 5% | 6,5 | AAA e gate de cobertura. Faltam a estratégia (o que testar) e testes de integração |
| **Total ponderado** | **100%** | **7,35 ≈ 7,4** | |

---

## 3. Pontos fortes

1. **Monolito justificado.** Mostra maturidade: escolhe a arquitetura pelo problema, não pela moda.
2. **CRUD síncrono e notificação assíncrona.** Separação correta: o cliente não espera Fraude ou Cartões.
3. **Publisher desacoplado dos consumidores** via Topic. Novas áreas entram sem mudar a API (princípio Open/Closed na arquitetura).
4. **Outbox Pattern** com o problema bem explicado (falha entre salvar e publicar).
5. **Outbox Publisher com trade-off explícito** (na API × Worker Service à parte). Escolher o mais simples para o escopo, sabendo como evoluir, é exatamente o raciocínio esperado.
6. **Retry + DLQ como regra para toda fila.** Nenhuma mensagem se perde em silêncio.
7. **Idempotência no consumidor.** Mostra que você entende que a entrega é *at-least-once*.
8. **Cache-aside com invalidação** em update/delete. Responde exatamente à pergunta de custo.
9. **Result Pattern** e **middleware global de exceção.** Separação correta entre erro de negócio e erro inesperado.
10. **Migrations na esteira** e `.AsNoTracking()` mostram vivência prática com EF Core.
11. **Segurança lembrada** mesmo fora do enunciado.

---

## 4. Pontos de atenção e melhorias

Prioridade: **Alta** = um avaliador sênior provavelmente vai questionar. **Média** = agrega bastante. **Baixa** = refinamento.

### 4.1 Camadas: Web ≠ Application, e "Service" duplica papéis — Alta

**Proposto:**

- "Web (ou Application)" com os controllers.
- Uma camada "Service" separada com as regras de negócio.

**Problema:**

- Na Clean Architecture, **Application** é a camada de casos de uso (orquestração), não a camada web.
- Ao chamar a Web de Application e criar um "Service" à parte, a estrutura vira um N-tier tradicional com outros nomes.
- Colocar as "regras de negócio" no Service, e não nas entidades, gera **domínio anêmico**. Isso contradiz o DDD pedido no enunciado.

**Melhoria:**

| Camada | Responsabilidade | Depende de |
|---|---|---|
| `Api` (Presentation) | Controllers MVC, middlewares, mapeamento de `Result` para HTTP/ProblemDetails, auth, Swagger | Application |
| `Application` | Casos de uso (commands/queries + handlers), DTOs, portas (`ICacheService`, `IUnitOfWork`) | Domain |
| `Domain` | Agregado `Conta`, value objects, eventos de domínio, `IContaRepository` | nada |
| `Infrastructure` | EF Core, repositórios, outbox, publicador, Redis, broker | Application, Domain |

- **Regra de dependência:** as dependências apontam sempre para dentro. O `Domain` não referencia ninguém.
- A `Api` referencia a `Infrastructure` **apenas** para registrar a injeção de dependência (composition root).

### 4.2 DDD de verdade: agregado, value object e invariantes — Alta

**Proposto:** `IEntity` + `BaseEntity` com `Id`.

**Problema:**

- Essa base é técnica, não de domínio. Ela é útil, mas não demonstra DDD.
- Há um equívoco de termo: entidades **implementam** `IEntity`, elas **não recebem** a interface por injeção de dependência. DI serve para serviços, não para entidades.

**Melhoria:**

- **Agregado `Conta`:**
  - Setters privados.
  - Criação via fábrica `Conta.Abrir(nome, cpf)`.
  - Comportamentos explícitos: `Ativar()`, `Inativar()`, `AlterarTitular(nome)`.
  - Invariantes, por exemplo: não inativar uma conta já inativa e não alterar uma conta excluída.
- **Value Object `Cpf`:**
  - Normaliza para apenas dígitos.
  - Valida os dígitos verificadores.
  - É imutável, com igualdade por valor.
  - Torna impossível existir uma `Conta` com CPF inválido.
- **Value Object `NomeTitular`**, opcional: tamanho mínimo/máximo e caracteres válidos.
- **Eventos de domínio:** a própria `Conta` registra `ContaAbertaEvent`, `ContaAtualizadaEvent` e `ContaEncerradaEvent`. A Infrastructure converte esses eventos em registros do outbox. O caso de uso não precisa se lembrar de publicar nada.
- **Linguagem ubíqua:** usar os termos do negócio (Conta, Titular, Abrir, Encerrar).

### 4.3 Outbox Publisher: várias instâncias e detalhes de implementação — Média

**Proposto:**

- Outbox Publisher em segundo plano, na mesma instância da API.
- Alternativa citada: um Worker Service à parte.

O desenho está correto e o trade-off foi bem colocado. Faltam detalhes que aparecem quando a API escala.

**Problema:**

- Com o publisher dentro da API, **cada instância da API roda o seu publisher**.
- Com 3 instâncias, 3 publishers leem a mesma tabela. O mesmo evento pode ser publicado várias vezes, além de gerar disputa no banco.
- A idempotência dos consumidores evita efeito duplicado, mas não evita o desperdício nem a confusão nos logs.

**Melhoria:**

- **Interceptor de `SaveChanges`:** grava a tabela `Outbox` (`Id`, `Tipo`, `Payload`, `OccurredAt`, `ProcessedAt`, `Tentativas`, `Erro`) na mesma transação da conta.
- **Leitura concorrente segura:** no PostgreSQL, `SELECT ... FOR UPDATE SKIP LOCKED` em lotes. Cada instância pega mensagens diferentes, sem publicação dupla. Alternativa: um lock distribuído para eleger um único publisher.
- **Na prática:** `BackgroundService` registrado com `AddHostedService`. Se for extraído para um Worker Service, o mesmo código é reaproveitado, porque a lógica fica na Infrastructure.
- **Limpeza** periódica das mensagens já processadas.
- **Alternativa:** usar uma biblioteca pronta (MassTransit, Wolverine). Verifique o licenciamento: o MassTransit passou a ter licença comercial a partir da v9.
- **Métrica operacional:** idade da mensagem pendente mais antiga (*outbox lag*), com alerta.

### 4.4 Ordenação, contrato e política de retry — Alta

**Problemas não tratados:**

- **Ordem:** `ContaAtualizada` pode chegar antes de `ContaCriada`.
- **Contrato:** não há schema nem versionamento do evento.
- **Retry "5x a cada 15 min":** retry e DLQ em toda fila é a decisão certa. O problema é o intervalo fixo e longo:
  - Uma falha transitória de segundos (ex.: timeout de rede) faz o evento esperar 15 minutos.
  - Até a mensagem ir para a DLQ, passam cerca de **75 minutos**.
  - No exemplo do enunciado, a área de Fraude pode passar mais de uma hora sem saber da conta, e as transações do cliente seriam barradas.
  - Erros permanentes (ex.: payload inválido) gastam as 5 tentativas sem chance de sucesso.

**Melhorias:**

- **Backoff exponencial com jitter:** por exemplo 5s → 30s → 2min → 10min → 30min. Falhas rápidas se recuperam rápido e falhas longas não sobrecarregam o broker.
- **Separar erro transitório de erro permanente:** erro permanente (*poison message*) vai **direto para a DLQ**, sem gastar retries.
- **Retry no publisher × retry no consumidor:**
  - No **publisher**, a própria tabela de outbox é durável. Se o broker estiver fora, o publisher continua tentando (com backoff) e **alerta**; não precisa de DLQ.
  - A **DLQ** faz mais sentido do lado do **consumidor**, para mensagens que ele não consegue processar.
- **DLQ monitorada:** alerta quando a profundidade for maior que 0, e um procedimento de *redrive* (reenvio) depois da correção.

- **Chave de ordenação = `ContaId`:**
  - Azure Service Bus: sessions.
  - SQS FIFO: `MessageGroupId`.
  - Kafka: partition key.
- **`AggregateVersion` no evento:** o consumidor descarta versões menores que a última aplicada.
- **Contrato versionado** (envelope padrão):

```json
{
  "eventId": "8f0c...uuid",
  "eventType": "ContaCriada",
  "eventVersion": 1,
  "occurredAt": "2026-12-16T13:45:00Z",
  "correlationId": "b1d2...",
  "aggregateId": "c9a7...uuid",
  "aggregateVersion": 1,
  "data": { "id": "c9a7...", "nomeTitular": "Maria Silva", "cpf": "12345678909", "status": "Ativa" }
}
```

- **Inbox Pattern:** é o nome formal da sua ideia de salvar os IDs dos eventos lidos. Vale nomear o padrão na entrevista.
- **LGPD no payload:** avaliar se todas as áreas precisam do CPF completo. Por exemplo, enviar só o `ContaId` + status para quem não precisa do CPF, ou restringir assinaturas por área.

### 4.5 Alinhamento de cloud — Média

**Problema:** o enunciado diz explicitamente que **"a AWS cobra por consulta"**. A proposta cita Azure Service Bus e Topic do Azure.

**Melhoria:** mostrar a solução na AWS e manter o desenho agnóstico.

| Necessidade | AWS | Azure | On-premises |
|---|---|---|---|
| Fan-out de eventos | **SNS topic + 1 fila SQS por área** (com DLQ) | Service Bus Topic + Subscriptions | RabbitMQ exchange fanout/topic |
| Cache | ElastiCache (Redis/Valkey) | Azure Cache for Redis | Redis |
| Banco | RDS PostgreSQL | Azure Database for PostgreSQL | PostgreSQL |

- A API depende de uma porta `IEventPublisher`. Trocar de cloud passa a ser só trocar o adapter na Infrastructure.

### 4.6 Cache: detalhes que fazem diferença — Média

O cache-aside está correto. Pontos para refinar:

1. **Stampede à meia-noite.**
   - Com TTL "até o fim do dia", **todas as chaves expiram juntas às 00:00** e o banco recebe um pico.
   - Use um TTL fixo (ex.: 24h a partir da primeira leitura) ou "fim do dia + jitter aleatório".
2. **Cache stampede por chave.** Várias requisições simultâneas na mesma chave fria vão todas ao banco. Use um lock por chave (*single-flight*).
3. **Invalidação depois do commit.**
   - Apague a chave **depois** que a transação confirmar.
   - Existe uma corrida: uma leitura concorrente pode gravar o valor antigo no cache logo após o delete.
   - Mitigação: o TTL como rede de segurança, ou uma segunda invalidação feita pela própria API ao consumir o seu evento `ContaAtualizada`.
4. **Cache negativo.** Guarde "conta não encontrada" com TTL curto, para que consultas repetidas a IDs inexistentes não batam no banco.
5. **Resiliência.** Se o Redis cair, a API **degrada para o banco** (circuit breaker). Ela não deve falhar.
6. **CPF em chave de cache.** Se houver busca por CPF, use um hash do CPF na chave, nunca o CPF em texto puro.
7. **Métrica de hit ratio.** Ela prova a economia prometida no enunciado. É um bom argumento de negócio.
8. **Complemento — Event-Carried State Transfer.**
   - Como as áreas já recebem os eventos com o estado da conta, elas podem manter uma **cópia local**.
   - Assim, elas **deixam de consultar a API**. É a maior redução de custo possível.
   - O cache resolve quem ainda consulta, e os eventos eliminam a necessidade de consultar.
9. **Cache HTTP.** `ETag` / `Cache-Control` permitem que os próprios clientes evitem chamadas repetidas.
10. **Testabilidade.** Use `TimeProvider` (nativo do .NET 8) para calcular o "fim do dia" e testar o TTL.

### 4.7 Persistência e dados — Média

| Proposto | Observação | Melhoria |
|---|---|---|
| `RepositoryBase` genérico | O `DbContext` do EF já é Unit of Work + Repository. Um repositório genérico costuma vazar abstração (`IQueryable`, métodos que nem todo agregado deve ter) | Repositório **por agregado**: `IContaRepository` só com o que o domínio precisa |
| Dapper para casos críticos | Válido em geral, mas aqui é YAGNI: uma tabela e um CRUD | Começar só com EF; adicionar Dapper se o profiling mostrar a necessidade |
| — | O CPF pode ser duplicado | **Índice único** no CPF (normalizado) + validação no caso de uso |
| — | Duas atualizações simultâneas: uma sobrescreve a outra (*lost update*) | **Concorrência otimista** (`xmin` no PostgreSQL / `rowversion` no SQL Server) + `If-Match`/`ETag` |
| — | Um POST repetido (retry do cliente) cria duas contas | Header `Idempotency-Key` no POST |

### 4.8 Semântica do DELETE — Média

**Problema:**

- Em banco, apagar fisicamente o registro de uma conta geralmente não é aceitável. Há obrigações regulatórias de retenção e de auditoria.
- A diferença entre "Inativa" (status) e "Deletada" também não foi definida.

**Melhoria:**

- **Exclusão lógica:** coluna `EncerradaEm` + *global query filter* no EF.
- Evento `ContaEncerrada` (ou `ContaDeletada`, conforme o enunciado).
- Definir com o negócio:
  - Inativa = bloqueio temporário e reversível.
  - Excluída/Encerrada = fim do relacionamento.
- Tratar a tensão com a LGPD (direito de eliminação × retenção legal) como decisão do jurídico/compliance.

### 4.9 Result Pattern: ajuste de justificativa — Baixa

- **Proposto:** "exceção gera custo alto de memória".
- **Ajuste:**
  - O custo principal das exceções é de **CPU**: captura de stack trace e desempilhamento.
  - O argumento mais forte é de **design**: o fluxo de erro fica explícito na assinatura do método e o compilador obriga o chamador a tratá-lo.
- **Complemento:** mapear `Result` → **ProblemDetails (RFC 9457)** em um único lugar da `Api`, para manter o formato de erro padronizado.

### 4.10 Segurança: de intenção para controles concretos — Média

**AuthN:**

- OAuth2/OIDC com JWT.
- Entre serviços: *client credentials*.

**AuthZ:**

- Policies/scopes por área, por exemplo:
  - Fraude: `contas:read`.
  - Onboarding: `contas:write`.
- Menor privilégio também no usuário do banco.

**Proteções de borda:**

- Rate limiting nativo do ASP.NET Core (`Microsoft.AspNetCore.RateLimiting`).
- WAF/Shield (AWS) ou API Gateway.

**LGPD (o CPF é dado pessoal):**

- Mascarar o CPF em logs.
- Criptografia em trânsito (TLS) e em repouso.
- Avaliar criptografia por coluna.
- Segredos em Secrets Manager / Key Vault, nunca no `appsettings`.

**Auditoria:**

- Registrar quem alterou o quê e quando.
- Os eventos ajudam, mas não substituem a trilha de auditoria.

### 4.11 Observabilidade — Média (ausente na proposta)

- **Logs estruturados** (Serilog) com `CorrelationId`.
- **OpenTelemetry:** tracing ponta a ponta API → Outbox → Broker → Consumidor, propagando `traceparent` nos headers da mensagem.
- **Métricas:** latência e erros por endpoint, hit ratio do cache, *outbox lag*, profundidade das DLQs.
- **Health checks** (`/health`) para banco, Redis e broker.

### 4.12 Testes: estratégia além do AAA — Média

- **Unitários de domínio:**
  - Validação do `Cpf`.
  - Transições de status.
  - Eventos de domínio gerados.
  - São os testes de maior valor e baratos de escrever.
- **Unitários de Application:**
  - Handlers com mocks de repositório, cache e publisher.
  - Cenários de cache hit e miss.
  - Invalidação no update e no delete.
- **Integração (diferencial):**
  - `WebApplicationFactory` + **Testcontainers** (PostgreSQL, Redis, RabbitMQ/LocalStack).
  - Validar que o outbox é gravado na mesma transação.
- **Gate de cobertura** no CI, como você propôs.

### 4.13 Entrega do teste — Média

- **`docker-compose`** com API, PostgreSQL, Redis e RabbitMQ/LocalStack, para o avaliador rodar tudo com um comando.
- **README** com:
  - Como rodar.
  - Endpoints.
  - Decisões técnicas, com link para estes dois documentos, que já funcionam como ADRs.
- **CI** (GitHub Actions): build, testes e cobertura.
- **Swagger/OpenAPI** habilitado.

---

## 5. Arquitetura revisada

### 5.1 Visão geral

```mermaid
flowchart LR
    Clientes["Áreas / Canais"] -->|"HTTPS + JWT"| GW["API Gateway / WAF<br/>Rate limiting"]
    GW --> Api

    subgraph Monolito["API de Contas (.NET 8)"]
        Api["Api (Presentation)<br/>Controllers MVC, ProblemDetails, Auth"]
        App["Application<br/>Commands / Queries / Handlers"]
        Dom["Domain<br/>Agregado Conta, VO Cpf, Eventos de domínio"]
        Inf["Infrastructure<br/>EF Core, Repos, Outbox, Cache, Publisher"]
        Pub["OutboxPublisher<br/>BackgroundService"]
        Api --> App --> Dom
        Inf -. implementa portas .-> App
        Inf -. implementa repositórios .-> Dom
    end

    Inf --> Redis[("Redis<br/>Cache-aside")]
    Inf --> PG[("PostgreSQL<br/>Contas + Outbox")]
    Pub -->|"lê pendentes"| PG
    Pub -->|"publica"| SNS{{"SNS Topic<br/>conta-eventos"}}
    SNS --> Q1["SQS Fraude + DLQ"] --> Fraude["Prevenção a Fraude"]
    SNS --> Q2["SQS Cartões + DLQ"] --> Cartoes["Cartões"]
    SNS --> Q3["SQS Outras + DLQ"] --> Outras["Outras áreas"]

    Monolito -. "OTel traces / métricas / logs" .-> Obs["Observabilidade"]
```

### 5.2 Escrita (criação de conta)

```mermaid
sequenceDiagram
    participant C as Cliente
    participant API as Api
    participant H as Handler (Application)
    participant D as Conta (Domain)
    participant DB as PostgreSQL
    participant P as OutboxPublisher
    participant T as SNS/SQS
    participant F as Consumidor (Fraude)

    C->>API: POST /api/v1/contas (Idempotency-Key)
    API->>H: AbrirContaCommand
    H->>D: Conta.Abrir(nome, cpf)
    D-->>H: Conta + ContaAbertaEvent
    H->>DB: BEGIN; INSERT Conta; INSERT Outbox; COMMIT
    H-->>API: Result.Success(id)
    API-->>C: 201 Created + Location

    loop polling
        P->>DB: SELECT pendentes FOR UPDATE SKIP LOCKED
        P->>T: Publish (key = ContaId)
        P->>DB: UPDATE Outbox SET ProcessedAt
    end
    T-->>F: ContaCriada
    F->>F: Inbox: EventId já processado? senão aplica
```

### 5.3 Estrutura da solução

```
src/
  KRT.Onboarding.Api/              -> Controllers, Middlewares, ProblemDetails, Auth, DI root
  KRT.Onboarding.Application/      -> Contas/Commands, Contas/Queries, Handlers, DTOs, Portas
  KRT.Onboarding.Domain/           -> Contas/Conta.cs, Cpf.cs, StatusConta.cs, Eventos/, IContaRepository
  KRT.Onboarding.Infrastructure/   -> Persistence (DbContext, Migrations, Repos), Outbox, Cache, Messaging
tests/
  KRT.Onboarding.Domain.Tests/
  KRT.Onboarding.Application.Tests/
  KRT.Onboarding.IntegrationTests/ -> Testcontainers + WebApplicationFactory
docker-compose.yml
README.md
docs/
```

### 5.4 Endpoints

| Método | Rota | Retorno | Observação |
|---|---|---|---|
| POST | `/api/v1/contas` | 201 + Location / 400 / 409 (CPF duplicado) | `Idempotency-Key` |
| GET | `/api/v1/contas/{id}` | 200 + ETag / 404 | Cache-aside |
| PUT | `/api/v1/contas/{id}` | 204 / 400 / 404 / 412 | `If-Match` (concorrência otimista); invalida o cache |
| PATCH | `/api/v1/contas/{id}/ativar` · `/inativar` | 204 / 404 / 422 | Comportamento de domínio explícito |
| DELETE | `/api/v1/contas/{id}` | 204 / 404 | Exclusão lógica; invalida o cache |

---

## 6. Perguntas prováveis do avaliador (preparação)

1. *"E se a API tiver 3 instâncias? Os 3 publishers publicam o mesmo evento?"* Não: `FOR UPDATE SKIP LOCKED` distribui as mensagens entre as instâncias (seção 4.3).
2. *"Por que 15 minutos entre tentativas?"* Melhor backoff exponencial com jitter, e erro permanente vai direto para a DLQ (seção 4.4).
3. *"E se o evento de atualização chegar antes do de criação?"* Chave de ordenação por `ContaId` + `AggregateVersion` (seção 4.4).
4. *"Por que Redis e não só `IMemoryCache`?"* Com várias instâncias da API, o cache em memória não é compartilhado e a invalidação não se propaga.
5. *"O que acontece se o Redis cair?"* Fallback para o banco e circuit breaker (seção 4.6).
6. *"Onde fica a regra 'não inativar conta inativa'?"* No agregado `Conta`, não no Service (seção 4.2).
7. *"Delete apaga a linha?"* Não: exclusão lógica, por retenção e auditoria (seção 4.8).
8. *"Como as áreas reduzem ainda mais as consultas?"* Event-Carried State Transfer (seção 4.6, item 8).

---

## 7. Veredito

**Nota: 7,4 / 10.**

- **Sênior** no desenho de integração: eventos, outbox com publisher, retry e DLQ, idempotência e cache com invalidação.
- **Pleno** em modelagem de domínio e em detalhes operacionais.

Com as melhorias de **Alta** prioridade (4.1, 4.2 e 4.4), a proposta chega a **~8,5**:

- Camadas corretas.
- Agregado `Conta` com o value object `Cpf`.
- Ordenação e contrato dos eventos.
- Retry com backoff exponencial e separação entre erro transitório e permanente.

Somando observabilidade, segurança concreta e a entrega com docker-compose, ela fica na faixa de **9+**.
