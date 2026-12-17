# Documentação do desafio

Esta pasta registra o **planejamento** da solução em duas fases. O objetivo foi separar o que é **conhecimento meu** do que é **melhoria sugerida por IA**.

| # | Documento | O que contém | Autoria |
|---|---|---|---|
| 1 | [Fase 1 — Arquitetura proposta](fase1-arquitetura-proposta.md) | A arquitetura que eu desenhei: camadas, persistência, eventos com Outbox, retry/DLQ, cache e segurança. **É a arquitetura implementada no código.** | Minha, sem IA nas decisões |
| 2 | [Fase 2 — Revisão e melhorias](fase2-revisao-e-melhorias.md) | Análise crítica da Fase 1: nota por critério, pontos fortes, 13 melhorias priorizadas, arquitetura revisada e perguntas prováveis de entrevista | IA, a meu pedido, depois da Fase 1 concluída |

![Esboço da arquitetura implementada](images/arquitetura.svg)

## Como as fases se relacionam

```mermaid
flowchart LR
    E["Enunciado<br/>Banco KRT"] --> F1["Fase 1<br/>Minha arquitetura<br/>(sem IA)"]
    F1 --> F2["Fase 2<br/>Revisão por IA<br/>nota 7,4/10"]
    F1 --> C["Código<br/>Fase 1 + ajuste AWS"]
    F2 -. roadmap .-> C
```

1. **Fase 1:** escrevi a arquitetura com o meu conhecimento. A IA só ajudou a organizar o texto e a responder dúvidas pontuais, sem sugerir alternativas.
2. **Fase 2:** com a Fase 1 fechada, pedi uma revisão completa: o que está bom, o que melhorar e uma nota.
3. **Implementação:** o código segue a **Fase 1**, porque o objetivo do teste é avaliar o meu conhecimento. Se a escolha fosse só minha, eu implementaria a Fase 2, por ser a versão revisada e de melhor qualidade.
4. **Único ajuste:** troquei as tecnologias genéricas por serviços **AWS** (SNS/SQS, ElastiCache, RDS), porque o enunciado cita a AWS. Esse ajuste está descrito na seção 9 da Fase 1.
5. **Roadmap:** as melhorias da Fase 2 que não foram aplicadas estão listadas no [README principal](../README.md#limitações-conhecidas-e-próximos-passos).

## Resumo das decisões da Fase 1

| Tema | Decisão |
|---|---|
| Estilo | Monolito em Clean Architecture (Web, Service, Domain, Infrastructure, Tests) |
| Erros | Result Pattern para regras de negócio e middleware global para exceções |
| Persistência | EF Core Code First + migrations, Repository + RepositoryBase, `AsNoTracking` |
| Notificação | Eventos em tópico (SNS) com uma fila por área (SQS) |
| Garantia de entrega | Outbox Pattern + Outbox Publisher em segundo plano + consumidores idempotentes |
| Falhas | Retry de 5 tentativas a cada 15 min + DLQ em toda fila |
| Custo de consulta | Cache Redis com TTL até o fim do dia e invalidação no update/delete |
| Qualidade | Testes unitários AAA com gate de cobertura na esteira |
