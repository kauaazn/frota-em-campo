# Decisões técnicas

Este documento explica **cada decisão de arquitetura** deste projeto e o motivo por trás
dela, pensando em alguém que vai estudar por ele e precisa conseguir explicar as escolhas
numa entrevista técnica — não só "o que" foi feito, mas "por quê" e "o que eu faria diferente
em produção".

## Índice

1. [Por que fila (RabbitMQ) entre o Simulador e a Ingestão](#1-por-que-fila-rabbitmq-entre-o-simulador-e-a-ingestão)
2. [Como a idempotência funciona](#2-como-a-idempotência-funciona)
3. [Por que ordenar/gravar pelo timestamp de coleta, não o de chegada](#3-por-que-ordenargravar-pelo-timestamp-de-coleta-não-o-de-chegada)
4. [Por que Redis para o último estado](#4-por-que-redis-para-o-último-estado)
5. [Como o status da máquina (Operando/Ociosa/Desligada) é derivado](#5-como-o-status-da-máquina-operandoociosadesligada-é-derivado)
6. [A regra de anomalia de combustível](#6-a-regra-de-anomalia-de-combustível)
7. [Retry e dead-letter queue](#7-retry-e-dead-letter-queue)
8. [Por que a frota é semeada (seed) em vez de criada dinamicamente](#8-por-que-a-frota-é-semeada-seed-em-vez-de-criada-dinamicamente)
9. [Estrutura em camadas (Domain / Infrastructure / Ingestion / Api)](#9-estrutura-em-camadas-domain--infrastructure--ingestion--api)
10. [O que eu faria diferente numa versão de produção](#10-o-que-eu-faria-diferente-numa-versão-de-produção)

---

## 1. Por que fila (RabbitMQ) entre o Simulador e a Ingestão

O Simulador representa o dispositivo de telemetria em campo: ele produz dados em um ritmo que
não tem relação com a capacidade do backend de processá-los, e principalmente, **não pode
ficar bloqueado esperando o backend responder** — se a máquina está sem sinal há horas e volta,
ela precisa conseguir "descarregar" o buffer rapidamente e seguir coletando.

Uma fila (RabbitMQ) desacopla produtor e consumidor:

- O Simulador publica e esquece (fire-and-forget, do ponto de vista dele). Se a Ingestão
  estiver fora do ar por alguns minutos, as mensagens continuam seguras na fila (ela é
  `durable`), sem perda de dados e sem o Simulador precisar saber disso.
- Dá para escalar o número de consumidores da Ingestão independentemente do número de
  máquinas simuladas.
- O padrão de **retry com fila de delay + dead-letter queue** (seção 7) só é natural de
  implementar porque existe uma fila no meio — com uma chamada HTTP síncrona direta do
  Simulador para a Ingestão, teríamos que implementar retry/backoff no próprio Simulador, o
  que não faz sentido: ele representa um dispositivo embarcado simples, não um orquestrador.

Por que RabbitMQ e não outra fila (Kafka, SQS, Azure Service Bus)? Para o volume e o padrão de
acesso aqui (mensagens individuais, roteamento simples, uma fila por "tópico"), RabbitMQ é mais
simples de operar localmente (painel de administração embutido, modelo de fila/exchange bem
conhecido) e dispensa a complexidade de partições/offsets do Kafka, que faria mais sentido se
o requisito fosse replay de histórico completo ou throughput muito maior com múltiplos
consumer groups independentes lendo o mesmo stream.

## 2. Como a idempotência funciona

Cada leitura é gerada pelo Simulador com um `Guid` **no momento da coleta**, não no momento do
envio. Esse `Guid` é a chave de idempotência da leitura em todo o pipeline.

No banco, `TelemetryReading.Id` é a chave primária de `telemetry_readings`
(`TelemetryReadingConfiguration.cs`). Uma chave primária já é, por definição, um índice único:
não foi necessário criar um índice único *adicional* — o enunciado pede "índice único no banco
+ tratamento de exceção", e a própria PK cumpre esse papel.

O fluxo de inserção (`TelemetryReadingRepository.TryInsertAsync`) é:

```csharp
if (_dbContext.Readings.Local.Any(r => r.Id == reading.Id))   // 1. duplicata dentro do mesmo lote
    return false;

_dbContext.Readings.Add(reading);
try
{
    await _dbContext.SaveChangesAsync();                       // 2. tenta inserir
    return true;
}
catch (DbUpdateException ex) when (IsUniqueViolation(ex))      // 3. duplicata entre lotes/processamentos
{
    return false;
}
```

**Não há nenhum `SELECT` prévio perguntando "essa leitura já existe?"** — exatamente como o
requisito pede. Existem duas camadas de defesa, porque uma duplicata pode se manifestar de
duas formas diferentes:

- **Duplicata dentro do mesmo lote** (o Simulador injeta isso de propósito): como todo o lote é
  processado com o mesmo `DbContext`, o *change tracker* do EF Core já rejeitaria a segunda
  tentativa de `Add` com uma `InvalidOperationException` em vez de chegar ao banco. Isso foi
  descoberto durante o desenvolvimento com um teste de integração real contra Postgres (não um
  teste com mocks) — é exatamente o tipo de bug que só aparece com infraestrutura de verdade, e
  é por isso que o teste de idempotência deste projeto roda contra um Postgres real via
  Testcontainers, não contra um repositório fake.
- **Duplicata entre lotes/execuções diferentes** (ex.: a mensagem foi processada, o worker
  travou antes de confirmar o ack, a mensagem volta para a fila e é processada de novo): aqui
  sim o banco rejeita com uma violação de unicidade (`PostgresException` com
  `SqlState == 23505`), que é capturada e tratada como "duplicata, ignorar".

Esse design dá **exactly-once do ponto de vista do efeito observável** (uma leitura nunca é
contada duas vezes), mesmo com uma fila que só garante *at-least-once delivery*.

## 3. Por que ordenar/gravar pelo timestamp de coleta, não o de chegada

Toda leitura carrega dois instantes conceituais: quando foi **coletada** na máquina
(`CollectedAtUtc`) e quando **chegou** ao backend (que nem é persistido — não importa). Em um
cenário com buffer offline, esses dois instantes podem divergir por horas.

Se o backend usasse o timestamp de chegada (ou um `created_at` do banco) para qualquer cálculo
de negócio, dados coletados há horas apareceriam "no presente", distorcendo:

- **Utilização diária** (`UtilizationCalculator`): uma leitura que chegou atrasada precisa
  contar para o dia em que foi *coletada*, não para o dia em que chegou.
- **Detecção de anomalia de combustível** (`FuelAnomalyDetector`): a janela de "15 pontos em 10
  minutos" só faz sentido entre dois instantes reais de coleta.
- **Estado "atual" da máquina** (seção 4): se uma leitura atrasada sobrescrevesse o estado
  usando o horário de chegada, uma máquina pareceria estar em um lugar/situação que já não é
  mais verdade.

Por isso, `CollectedAtUtc` é o único timestamp que entra em qualquer regra de negócio, e é o
campo usado para ordenar, para o índice `(MachineId, CollectedAtUtc)` e para encontrar "a
leitura anterior" na detecção de anomalia (`GetLatestBeforeAsync`).

## 4. Por que Redis para o último estado

O endpoint `GET /machines` precisa responder rápido com o estado atual de todas as máquinas —
é uma consulta "me dê o snapshot mais recente", feita com frequência (ex.: um dashboard que
atualiza a cada poucos segundos). Calcular isso a partir de `telemetry_readings` toda vez
(`SELECT ... ORDER BY CollectedAtUtc DESC LIMIT 1` por máquina) funciona, mas é trabalho
repetido para uma pergunta cuja resposta já foi calculada no momento em que a leitura foi
ingerida.

Redis guarda esse resultado pré-calculado como `MachineLastState` (JSON), com a chave
`frota:machine-state:{machineId}`. O ganho real não é só velocidade — é que o **cache já
resolve a regra de "não deixar uma leitura atrasada sobrescrever uma mais nova"**
(`MachineStateFreshnessRule`, testada isoladamente em `MachineStateFreshnessRuleTests`) de
forma atômica, via um script Lua (`RedisMachineStateCache.SetIfNewerAsync`):

```lua
local existing = redis.call('GET', KEYS[2])          -- timestamp (ticks) já armazenado
if (existing == false) or (tonumber(ARGV[2]) > tonumber(existing)) then
    redis.call('SET', KEYS[1], ARGV[1])              -- grava o novo estado (JSON)
    redis.call('SET', KEYS[2], ARGV[2])              -- grava o novo timestamp
    return 1
end
return 0
```

Por que um script Lua e não um simples "ler, comparar em C#, escrever"? Porque ler-comparar-
escrever em três chamadas separadas tem uma condição de corrida: se dois workers da Ingestão
processarem leituras da mesma máquina ao mesmo tempo (plausível ao escalar horizontalmente o
número de consumidores), ambos podem ler o mesmo valor antigo, os dois decidirem "sou mais
novo" e o último a escrever "ganhar", mesmo que não seja de fato o mais recente. O script Lua
roda inteiro, atomicamente, dentro do Redis — então o compare-and-set é uma única operação
indivisível. É um detalhe pequeno no código, mas é o tipo de coisa que mostra que a regra "só
atualiza se for mais recente" foi pensada para valer **mesmo sob concorrência**, não só no
caminho feliz de um único worker.

## 5. Como o status da máquina (Operando/Ociosa/Desligada) é derivado

O enunciado define os três estados (`Operating`, `Idle`, `Off`) mas as leituras trazem apenas
RPM (entre outros campos), sem um sinal explícito "ligada/desligada". A decisão aqui foi
derivar o status a partir de faixas de RPM, configuráveis
(`MachineStatusClassifier`, limite padrão de 800 RPM):

- `RPM == 0` → `Off` (motor parado).
- `0 < RPM <= limite` → `Idle` (motor ligado, em marcha lenta, máquina não está trabalhando).
- `RPM > limite` → `Operating`.

**Trade-off assumido**: isso não distingue "motor ligado parado no pátio" (idle real) de
situações mais sutis que uma máquina de verdade reportaria com sensores adicionais (velocidade
do GPS, sensor de implemento/lança em uso, carga no motor). Numa integração real com hardware
de telemetria (ex.: J1939/CAN bus de máquinas pesadas), esses sinais normalmente já vêm prontos
do próprio equipamento, e o backend não precisaria inferir nada — bastaria mapear o status que
o dispositivo já envia. Aqui, sem esses sinais, o RPM é a aproximação mais simples e defensável,
e fica isolada numa única classe pequena e testada, fácil de trocar depois.

## 6. A regra de anomalia de combustível

Implementada em `FuelAnomalyDetector`: dado um par de leituras consecutivas (por
`CollectedAtUtc`) da mesma máquina, dispara quando **todas** as condições são verdadeiras:

- a diferença de tempo entre as duas é no máximo 10 minutos (configurável);
- o RPM é zero nas duas leituras (máquina parada nas duas pontas do intervalo);
- a queda de combustível é maior que 15 pontos percentuais (configurável).

A exigência de RPM zero nas duas pontas é deliberada: uma queda de 15 pontos em 10 minutos
**enquanto a máquina está trabalhando** é consumo normal (um caminhão fora-de-estrada
carregado consome combustível rápido), não é sinal de furto/vazamento. O padrão que realmente
indica furto ou vazamento é justamente combustível desaparecendo **enquanto a máquina não
está em uso**.

Na Ingestão, a verificação busca a leitura anterior **no banco, por timestamp de coleta**
(`GetLatestBeforeAsync`), não "a leitura anterior no lote que chegou agora" — isso é o que
garante que a regra funcione corretamente mesmo com leituras fora de ordem: não importa a
ordem de chegada, a comparação é sempre contra o vizinho cronológico real já persistido.

**Limitação conhecida e assumida**: a verificação só olha para o par (leitura nova, seu
antecessor imediato) no momento em que a leitura nova é inserida. Se uma leitura atrasada for
inserida *retroativamente* entre duas leituras que já existiam e já foram avaliadas, o par
"leitura seguinte + seu antecessor original" não é reavaliado automaticamente — ele já foi
avaliado contra o antecessor errado no passado. Isso é um trade-off de simplicidade: resolver
isso de forma geral exigiria reprocessar leituras vizinhas a cada inserção fora de ordem (ou um
job de reconciliação periódico). Para o volume e a janela de atraso realista deste projeto, o
caso é raro e a decisão foi documentar a limitação em vez de adicionar complexidade para um
cenário de borda. Numa versão de produção, eu adicionaria um job de reconciliação assíncrono
("reavaliar os vizinhos de uma leitura inserida fora de ordem") rodando separado do caminho
crítico de ingestão.

## 7. Retry e dead-letter queue

Três filas (`RabbitMqTopology`):

- `telemetry.readings` — fila principal, consumida pela Ingestão com **ack manual**.
- `telemetry.readings.retry` — fila de espera com TTL (`x-message-ttl`) e
  `x-dead-letter-exchange`/`x-dead-letter-routing-key` apontando de volta para a fila
  principal. Uma mensagem publicada aqui "dorme" pelo tempo do TTL e, quando expira, o próprio
  RabbitMQ a move de volta para `telemetry.readings` — sem nenhum timer ou polling no código da
  aplicação.
- `telemetry.readings.dlq` — destino final de mensagens que não puderam ser processadas.

O número de tentativas é controlado por um header próprio na mensagem (`x-retry-count`), que o
`ReadingsConsumerHostedService` incrementa a cada falha antes de republicar na fila de retry.
Ao exceder `Ingestion:MaxRetryCount`, a mensagem vai para a DLQ em vez de ser tentada de novo.
Uma mensagem que **nem consegue ser desserializada** (JSON inválido) vai direto para a DLQ, sem
passar por retry — não faz sentido tentar de novo algo que vai falhar sempre pelo mesmo motivo.

Por que uma fila de retry com TTL em vez de, por exemplo, reenviar a mensagem (nack com
`requeue: true`) imediatamente? Porque reenviar imediatamente para a mesma fila, numa falha
transiente (ex.: Postgres momentaneamente indisponível), geraria um loop apertado consumindo
CPU e logs sem dar tempo para o problema se resolver. O delay dá um respiro.

## 8. Por que a frota é semeada (seed) em vez de criada dinamicamente

`FrotaEmCampo.Domain.SeedMachines` define uma lista fixa de máquinas (Ids, nomes, tipos), usada
tanto pela migration inicial (`HasData` em `MachineConfiguration`) quanto pelo Simulador. Isso
garante que os `MachineId` que o Simulador publica **sempre** correspondam a uma `Machine` que
já existe no banco (satisfazendo a chave estrangeira de `telemetry_readings.MachineId`), sem
que os dois projetos precisem se coordenar em tempo de execução (ex.: Simulador perguntando à
API "quais máquinas existem?" antes de começar a publicar).

Numa aplicação real, as máquinas seriam cadastradas via um fluxo de administração (ou
sincronizadas de um sistema de gestão de frota), não fixas no código. Aqui, fixá-las simplifica
o projeto de demonstração sem comprometer a correção de nenhuma regra de negócio.

## 9. Estrutura em camadas (Domain / Infrastructure / Ingestion / Api)

- **Domain**: só regras de negócio puras (`MachineStatusClassifier`, `FuelAnomalyDetector`,
  `MachineStateFreshnessRule`, `UtilizationCalculator`) e entidades. Zero dependência de
  EF Core, RabbitMQ, Redis ou ASP.NET — por isso são as classes mais fáceis de testar
  (testes unitários puros, sem Docker, sem mocks de infraestrutura) e as que eu testaria com
  mais profundidade numa entrevista.
- **Infrastructure**: tudo que fala com o mundo externo (Postgres via EF Core, RabbitMQ, Redis).
  Os repositórios (`ITelemetryReadingRepository` etc.) escondem detalhes de EF Core de quem os
  consome.
- **Ingestion** e **Api**: camadas de aplicação. Não têm regra de negócio própria — orquestram
  chamadas entre repositórios/cache e as classes de `Domain`. O `ReadingsConsumerHostedService`,
  por exemplo, só lida com transporte (ack, retry, DLQ); toda a lógica de processamento está em
  `ReadingBatchProcessor`, que por sua vez delega as decisões de negócio para `Domain`.

Essa separação é o que permite testar a regra "15 pontos em 10 minutos com RPM zero" sem
precisar de um RabbitMQ, um Postgres ou um Redis rodando — e, ao mesmo tempo, testar a
idempotência (que é inerentemente uma questão de infraestrutura: como o Postgres reage a um
índice único) contra um Postgres real via Testcontainers, sem reescrever a regra em um mock que
poderia mentir sobre o comportamento real do banco.

## 10. O que eu faria diferente numa versão de produção

- **Histórico de telemetria em ClickHouse (ou outro OLAP colunar), não só Postgres.**
  `telemetry_readings` cresce indefinidamente e é consultada majoritariamente por intervalo de
  tempo e agregações (utilização, séries temporais de combustível/RPM) — exatamente o padrão de
  acesso que um banco colunar como ClickHouse atende muito melhor que um OLTP relacional em
  escala (ingestão em lote de alta taxa, compressão por coluna, agregações que varrem milhões de
  linhas em milissegundos). Eu manteria o Postgres como fonte "operacional" (máquinas, alertas,
  o estado mais recente) e moveria o histórico bruto de leituras para o ClickHouse, com a
  Ingestão escrevendo nos dois (ou só no ClickHouse, com um processo de agregação periódica
  alimentando o que o Postgres precisa).

- **Kubernetes para operar os três serviços de longa duração** (`api`, `ingestion`, e múltiplas
  réplicas do `ingestion` conforme a fila cresce). Isso implicaria:
  - `Deployment` + `HorizontalPodAutoscaler` para a Ingestão, escalando por profundidade da fila
    (ex.: via KEDA observando `telemetry.readings`) em vez de CPU — a carga de trabalho aqui é
    de I/O (banco, Redis, rede), não de CPU.
  - `readinessProbe`/`livenessProbe` apontando para `/health` na API (já implementado) e um
    endpoint equivalente na Ingestão.
  - Secrets do Kubernetes para as credenciais de Postgres/RabbitMQ/Redis em vez de
    `appsettings.json` em texto plano (aqui aceitável para um projeto de demonstração local).
  - Com múltiplas réplicas da Ingestão consumindo a mesma fila, leituras da mesma máquina podem
    ser processadas por workers diferentes ao mesmo tempo — é exatamente o cenário que o CAS do
    Redis (seção 4) já foi desenhado para suportar corretamente; eu adicionaria particionamento
    por `MachineId` (ex.: fila por hash do Id, ou RabbitMQ Sharding Plugin) para reduzir ainda
    mais a concorrência entre workers na mesma máquina, embora a correção não dependa disso.

- **Observabilidade**: OpenTelemetry (traces ligando "mensagem publicada pelo Simulador" →
  "processada pela Ingestão" → "visível na API") e métricas (profundidade das filas, taxa de
  duplicatas ignoradas, taxa de alertas gerados, latência de ingestão end-to-end). Os logs
  estruturados atuais (lote recebido, duplicata ignorada, alerta gerado) seriam o ponto de
  partida natural para instrumentar isso.

- **Autenticação/autorização na API** — hoje os endpoints são públicos (projeto de
  demonstração). Em produção, no mínimo um esquema de API key ou OAuth2/JWT, e provavelmente
  mTLS entre os serviços internos (Api/Ingestion ↔ Postgres/Redis/RabbitMQ) em vez de rede
  "confiada" por padrão.

- **Retenção e particionamento da tabela de leituras** — mesmo mantendo Postgres para dados
  recentes, eu particionaria `telemetry_readings` por intervalo de tempo (partições mensais,
  por exemplo) para manter índices pequenos e permitir descartar/arquivar partições antigas sem
  um `DELETE` custoso.

- **Testes de carga do pipeline de ingestão** — simular um volume realista de máquinas e
  leituras por segundo para validar o dimensionamento de `PrefetchCount`, o número de réplicas
  da Ingestão e o comportamento da fila de retry sob estresse, algo que não cabe no escopo de
  um projeto de portfólio mas seria obrigatório antes de um go-live real.
