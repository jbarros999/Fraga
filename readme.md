# Finance Processor

Serviço de processamento de eventos financeiros (crédito e débito) com foco em **consistência de saldo**, **idempotência** e **comportamento seguro sob concorrência**.

Este projeto foi desenvolvido como parte de um teste técnico para avaliar decisões arquiteturais próximas de um cenário real de produção.

---

## Visão Geral

O sistema consome eventos financeiros via **RabbitMQ**, processa esses eventos em um **Worker .NET**, e persiste os dados em **PostgreSQL**.  
Toda a aplicação é executada em **containers Docker**, incluindo observabilidade básica com **ElasticSearch e Kibana**.

O principal objetivo é garantir que:

- Um evento nunca seja processado mais de uma vez  
- O saldo de uma conta nunca fique inconsistente  
- O sistema suporte concorrência e reprocessamento  
- O processamento seja transacional e observável  

---

## Contexto do Problema

Os eventos financeiros podem:

- Chegar duplicados  
- Chegar fora de ordem  
- Ser processados de forma concorrente  

Mesmo nesses cenários, o sistema deve manter o saldo correto e permitir reprocessamento seguro em caso de falhas.

---

## Arquitetura

A solução foi mantida **intencionalmente simples**, composta por um único serviço consumidor.

### Componentes

- .NET Worker Service  
- MassTransit + RabbitMQ  
- PostgreSQL  
- ElasticSearch + Kibana  
- Docker / Docker Compose  

A opção por um único serviço reduz complexidade desnecessária e mantém o foco nos problemas centrais do teste: idempotência, concorrência e consistência.

---

## Evento de Entrada

```json
{
  "eventId": "uuid",
  "accountId": "uuid",
  "type": "CREDIT | DEBIT",
  "amount": 150.75,
  "occurredAt": "2026-01-30T10:15:00Z"
}
```

---

## Idempotência (Inbox Pattern)

Para garantir que um evento nunca seja processado mais de uma vez, foi implementado o **Inbox Pattern**.

Cada evento recebido é persistido antes do processamento efetivo.

### Tabela `InboxMessages`

- `EventId` (PK)  
- `Status` (InProgress, Processed, Failed)  
- `ReceivedAt`  
- `ProcessedAt`  

### Comportamento

- Evento já `Processed` → ignorado  
- Evento `InProgress` → retry controlado  
- Evento inexistente → registrado e processado  

Essa abordagem garante segurança contra duplicidade e reentrega de mensagens, inclusive em cenários concorrentes.

---

## Consistência de Saldo e Concorrência

A atualização do saldo é feita de forma transacional utilizando **controle de concorrência otimista** no PostgreSQL.

Cada conta possui uma versão (RowVersion / xmin).  
Se dois eventos tentarem atualizar o mesmo saldo ao mesmo tempo:

- Um commit é aceito  
- O outro falha  
- O MassTransit executa retry automaticamente  
- A idempotência impede efeitos colaterais  

Essa estratégia evita locks pessimistas e escala melhor sob carga.

---

## Transações

Todo o fluxo de processamento ocorre dentro de uma única transação:

- Registro do evento na Inbox  
- Atualização do saldo da conta  
- Registro de mensagens na Outbox (quando aplicável)  

A mensagem só é confirmada no RabbitMQ após commit bem-sucedido.

---

## Outbox Pattern

Foi utilizado um **Outbox Pattern simples** para garantir consistência entre banco e mensageria.

### Tabela `OutboxMessages`

- `Id`  
- `Payload`  
- `CreatedAt`  
- `Processed`  

O objetivo aqui é demonstrar o padrão sem adicionar complexidade desnecessária.  
Eventos de domínio só são publicados se a transação for concluída com sucesso.

---

## Observabilidade

### Logs

- Serilog  
- Logs estruturados enviados ao ElasticSearch  
- Campos relevantes:  
  - `CorrelationId`  
  - `EventId`  
  - `AccountId`  
  - `Status` do processamento  

O `CorrelationId` do MassTransit é propagado automaticamente, permitindo rastrear uma mensagem desde o consumo até o log final no Kibana.

---

## Testes Automatizados

Os testes cobrem cenários críticos de produção:

- Evento duplicado não altera saldo  
- Concorrência na atualização de saldo  
- Reprocessamento seguro após falha  

Os testes utilizam ambiente isolado para simular o comportamento real do sistema.

---

## Execução com Docker

### Pré-requisitos

- Docker Desktop  
- Docker Compose  

### Subir o ambiente completo

```bash
docker compose up --build
```

O ambiente inclui:

- Aplicação  
- RabbitMQ  
- PostgreSQL  
- ElasticSearch  
- Kibana  

Todas as configurações são feitas via variáveis de ambiente.
Os containers possuem health checks para facilitar observabilidade e troubleshooting em ambiente containerizado.

---

## Dead Letter / Poison Messages

- Retries automáticos configurados no MassTransit  
- Após exceder o número de tentativas, a mensagem é enviada para a Dead Letter Queue  
- O evento é marcado como `Failed` na Inbox para análise posterior  

---

## Escalabilidade

A aplicação pode ser escalada horizontalmente com múltiplas instâncias do consumidor.

A combinação de:

- Idempotência por evento  
- Controle de concorrência no banco  
- Distribuição de mensagens pelo RabbitMQ  

garante consistência mesmo com processamento paralelo.

---

## Trade-offs e Decisões

- Controle de concorrência otimista foi escolhido em vez de locks pessimistas  
- Arquitetura simples para manter foco no problema principal  
- Outbox propositalmente enxuto  
- Elastic utilizado apenas para logs, evitando métricas fora do escopo do teste  

---

## Considerações Finais

Esta solução prioriza clareza, consistência e decisões técnicas aplicáveis a ambientes de produção, evitando complexidade desnecessária para o escopo proposto.
