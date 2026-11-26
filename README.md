# Frota em Campo

Plataforma de telemetria de frota (caminhões, escavadeiras, pás carregadeiras) pensada para o
cenário de mineração/florestal/agro: máquinas que passam boa parte do tempo **sem sinal**.

Projeto de portfólio para uma vaga de Desenvolvedor Backend .NET, construído com .NET 10,
PostgreSQL, RabbitMQ, Redis e Docker.

## O problema

Em operações de campo (mineração, florestal, agro), as máquinas nem sempre têm conectividade.
O dispositivo de telemetria de cada máquina continua coletando leituras (GPS, horímetro, RPM,
nível de combustível) mesmo sem sinal, e só consegue transmitir quando a conexão volta — em
lote, de uma vez. Isso cria três problemas que o backend precisa resolver corretamente:

1. **Leituras atrasadas** - uma leitura coletada às 10h pode só chegar ao backend às 10h30,
   depois de várias leituras mais recentes de outras máquinas (ou até da mesma máquina, se o
   lote for processado fora de ordem).
2. **Leituras fora de ordem** - dentro de um lote, ou entre lotes, a ordem de chegada não é a
   ordem de coleta.
3. **Leituras duplicadas** - uma falha de rede no meio do envio de um lote pode fazer o
   dispositivo reenviar leituras que já tinham sido entregues.

Um backend que simplesmente grava "o que chegar, na hora que chegar" vai corromper o estado
atual das máquinas (mostrando um estado antigo como se fosse o mais recente), contar leituras
duplicadas nas métricas de utilização e gerar alertas de combustível incorretos. Este projeto
resolve isso na camada de ingestão, com testes cobrindo cada uma dessas regras.

O [Simulador](#simulador) reproduz esse cenário de propósito: cada máquina alterna entre "com
sinal" e "sem sinal", acumula leituras localmente enquanto está offline e, ao reconectar,
publica tudo de uma vez em lote — embaralhando a ordem de alguns lotes e reenviando leituras
duplicadas, tudo de propósito.

## Arquitetura

```mermaid
flowchart LR
    subgraph Simulador["FrotaEmCampo.Simulator"]
        SIM["Simula N máquinas:\nbuffer offline, lote ao reconectar,\nduplicatas e lotes embaralhados"]
    end

    subgraph Broker["RabbitMQ"]
        Q1[["telemetry.readings"]]
        Q2[["telemetry.readings.retry\n(TTL → dead-letter de volta p/ main)"]]
        Q3[["telemetry.readings.dlq"]]
    end

    subgraph Ingestao["FrotaEmCampo.Ingestion (Worker)"]
        CONS["Consumer\n(ack manual, retry, DLQ)"]
        PROC["ReadingBatchProcessor\n- idempotência (insert + unique index)\n- ordena por timestamp de coleta\n- detecta anomalia de combustível"]
        CONS --> PROC
    end

    subgraph Dados["Armazenamento"]
        PG[(PostgreSQL\nmachines, telemetry_readings,\nfuel_alerts)]
        REDIS[(Redis\núltimo estado por máquina,\nCAS por timestamp)]
    end

    subgraph API["FrotaEmCampo.Api (Minimal API)"]
        EP["/machines  /machines/{id}\n/machines/{id}/readings\n/machines/{id}/utilization\n/alerts  /health"]
    end

    CLIENT["Cliente / Swagger UI"]

    SIM -- "lote de leituras (JSON)" --> Q1
    Q1 --> CONS
    CONS -- "falha transiente" --> Q2
    Q2 -- "TTL expira" --> Q1
    CONS -- "mensagem inválida\nou falhas esgotadas" --> Q3
    PROC --> PG
    PROC -- "só atualiza se\nmais recente (CAS)" --> REDIS
    EP --> PG
    EP --> REDIS
    CLIENT --> EP
```

**Por que cada peça está aí** está em detalhe em [`docs/DECISOES.md`](docs/DECISOES.md) — vale a
leitura antes de uma entrevista técnica sobre este projeto.

## Como rodar

Requisitos: Docker e Docker Compose.

```bash
docker compose up --build
```

Isso sobe, nesta ordem (com health checks garantindo a ordem de dependência):

| Serviço | Porta | Descrição |
|---|---|---|
| `postgres` | 5432 | PostgreSQL 17 |
| `rabbitmq` | 5672 / 15672 | Broker + painel de gerenciamento (`guest`/`guest`) |
| `redis` | 6379 | Cache do último estado das máquinas |
| `api` | 8080 | API HTTP (Swagger em `/swagger`) |
| `ingestion` | - | Worker que consome a fila e aplica as migrations automaticamente |
| `simulator` | - | Gera tráfego de telemetria continuamente |

Depois de alguns segundos, com o `simulator` e o `ingestion` rodando, já há dados reais fluindo
pelo sistema. Abra `http://localhost:8080/swagger` para explorar a API, ou
`http://localhost:15672` para ver as filas do RabbitMQ em tempo real.

### Rodando sem Docker

Com o SDK do .NET 10 instalado e Postgres/RabbitMQ/Redis acessíveis localmente (ajuste as
connection strings em cada `appsettings.json`):

```bash
dotnet build FrotaEmCampo.sln
dotnet run --project src/FrotaEmCampo.Ingestion   # aplica as migrations e começa a consumir
dotnet run --project src/FrotaEmCampo.Api
dotnet run --project src/FrotaEmCampo.Simulator
```

### Testes

```bash
dotnet test FrotaEmCampo.sln
```

A suíte tem testes puramente unitários (regras de domínio) e testes de integração que
precisam de Docker (Postgres/Redis reais via [Testcontainers](https://dotnet.testcontainers.org/)).
Estes últimos se auto-marcam como `Skipped` quando o Docker não está disponível — no CI
(GitHub Actions, que já tem Docker) eles rodam normalmente.

## Exemplos de chamadas à API

```bash
# Lista todas as máquinas com o último estado conhecido (vindo do Redis)
curl http://localhost:8080/machines

# Uma máquina específica
curl http://localhost:8080/machines/11111111-0000-0000-0000-000000000001

# Leituras de uma máquina em um intervalo, paginado
curl "http://localhost:8080/machines/11111111-0000-0000-0000-000000000001/readings?from=2026-01-01T00:00:00Z&to=2026-01-02T00:00:00Z&page=1&pageSize=50"

# Horas operando / ociosa / desligada em um dia
curl "http://localhost:8080/machines/11111111-0000-0000-0000-000000000001/utilization?date=2026-01-01"

# Alertas de combustível (todos, ou filtrados por máquina/período)
curl http://localhost:8080/alerts
curl "http://localhost:8080/alerts?machineId=11111111-0000-0000-0000-000000000001&from=2026-01-01T00:00:00Z"

# Health check (Postgres + Redis + RabbitMQ)
curl http://localhost:8080/health
```

As máquinas simuladas usam IDs fixos (ver `FrotaEmCampo.Domain.SeedMachines`), já populados
pela migration inicial:

| Id | Nome | Tipo |
|---|---|---|
| `11111111-0000-0000-0000-000000000001` | Caminhão Fora-de-Estrada 01 | Truck |
| `11111111-0000-0000-0000-000000000002` | Caminhão Fora-de-Estrada 02 | Truck |
| `22222222-0000-0000-0000-000000000001` | Escavadeira Hidráulica 01 | Excavator |
| `22222222-0000-0000-0000-000000000002` | Escavadeira Hidráulica 02 | Excavator |
| `33333333-0000-0000-0000-000000000001` | Pá Carregadeira 01 | Loader |

## Como ver os alertas acontecendo

O Simulador, de propósito, injeta ocasionalmente uma queda abrupta de combustível (15 a 30
pontos percentuais) enquanto uma máquina está parada (RPM = 0) — exatamente o padrão que
caracteriza furto ou vazamento. Isso é controlado por
`Simulator:FuelTheftInjectionProbability` no `appsettings.json` do Simulador (padrão: 3% de
chance por tick, por máquina parada).

Para ver isso acontecendo:

1. `docker compose up --build` e espere um ou dois minutos.
2. Acompanhe os logs da ingestão: `docker compose logs -f ingestion` — procure por
   `Fuel alert generated for machine ...`.
3. Ou simplesmente consulte `curl http://localhost:8080/alerts` periodicamente.

A regra em si (o que conta como anomalia) está implementada em
`FrotaEmCampo.Domain.Rules.FuelAnomalyDetector` e é coberta por testes unitários em
`tests/FrotaEmCampo.Tests/Domain/FuelAnomalyDetectorTests.cs`.

## Simulador

Simula um número fixo de máquinas (a frota semeada na migration) gerando uma leitura a cada
`Simulator:TickIntervalSeconds` segundos. Cada máquina alterna de forma independente entre
"com sinal" e "sem sinal" (`GoOfflineProbability` / `ComeOnlineProbability`); enquanto sem
sinal, as leituras ficam em um buffer local e são publicadas todas juntas, em um único lote,
no momento em que o sinal volta. Antes de publicar, há uma chance configurável
(`DuplicateReadingProbability`, `ShuffleBatchProbability`) de o lote conter uma leitura
duplicada e/ou vir fora de ordem — tudo de propósito, para exercitar a idempotência e a
ordenação por timestamp de coleta no lado da ingestão.

## Uso de IA

Este projeto foi desenvolvido com o [Claude Code](https://claude.com/claude-code), com revisão
minha em cada etapa (solution e domínio → infraestrutura → ingestão → simulador → API → Docker/CI
→ documentação), rodando build e testes ao final de cada uma antes de avançar para a próxima.
Decisões de arquitetura, nomes, trade-offs e o conteúdo de `docs/DECISOES.md` foram revisados
por mim para garantir que eu entendo e consigo explicar cada escolha tecnicamente.
