# FinanceProcessor

Pipeline de processamento de eventos financeiros com **idempotência**, **mensageria**, **persistência**, **observabilidade com Elastic Stack** e **execução via Docker Compose**.

Este projeto foi construído como resposta a um teste técnico com foco em arquitetura, concorrência e observabilidade.

---

## Arquitetura

* **Worker .NET**
  * Processamento de eventos idempotente
    * Consumo via **RabbitMQ** usando **MassTransit**
    * Logs estruturados com **Serilog (JSON)**

  * **PostgreSQL**
    * Persistência dos eventos processados
    * Controle de idempotência

* **Elastic Stack**
  * **Elasticsearch**: armazenamento dos logs
  * **Kibana**: visualização e análise
  * **Filebeat**: coleta dos logs do container

* **Docker Compose**

  * Orquestração de todos os serviços
  * Ambiente reprodutível

---

## Serviços (docker-compose)

* `finance_app` – Worker .NET
* `finance_rabbitmq` – Mensageria
* `finance_postgres` – Banco de dados
* `finance_elasticsearch` – Logs
* `finance_kibana` – UI de observabilidade
* `finance_filebeat` – Coleta de logs
* `kibana_setup` – Bootstrap automático (DataView)

---

## Como executar

```bash
docker compose up --build
```

Após a subida:

* **RabbitMQ**: [http://localhost:15672](http://localhost:15672)
* **Kibana**: [http://localhost:5601](http://localhost:5601)

O **DataView é criado automaticamente** no Kibana via container `kibana_setup`.

---

## Observabilidade

* Logs estruturados em JSON (Serilog)
* Filebeat lê os logs do container do Worker
* Elasticsearch indexa automaticamente
* Kibana já inicia com DataView configurado

Exemplo de campos:

* `@timestamp`
* `level`
* `message`
* `service`
* `correlationId`

---

## Idempotência

A idempotência é garantida por:

* Identificador único do evento
* Persistência no PostgreSQL
* Verificação antes do processamento

Mesmo sob concorrência ou reentrega de mensagens, o evento é processado **uma única vez**.

---

## Testes

* Testes automatizados cobrindo:

  * Concorrência
  * Idempotência
  * Reprocessamento

---

## Versionamento (Git)

Recomendado versionar:

* Código-fonte
* docker-compose.yml
* Configurações do Filebeat
* Scripts de bootstrap do Kibana
* README.md

Não versionar:

* `.env` (segredos)
* Volumes Docker

---

## Trade-offs e decisões

* Elastic Stack local via Docker para simplicidade
* Filebeat ao invés de logging direto no Elastic
* Docker Compose em vez de Kubernetes

Decisões focadas em **clareza arquitetural**, **reprodutibilidade** e **avaliação técnica**.

---

## Requisitos atendidos

✔ Processamento idempotente de eventos
✔ RabbitMQ / MassTransit
✔ PostgreSQL
✔ Docker / docker-compose
✔ Observabilidade com Elastic
✔ Testes automatizados de concorrência
✔ Documentação clara (README)

---
---

Jorge Barros  
Desenvolvedor Sênior
