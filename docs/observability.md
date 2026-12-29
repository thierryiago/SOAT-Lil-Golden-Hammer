# OBS-1: logs estruturados e correlação

A API emite um objeto JSON compacto por linha no stdout, por Serilog. O mesmo formato deve ser usado pelos futuros componentes Lambda e API Gateway. Não é necessário habilitar um coletor para executar localmente: os eventos ficam disponíveis em `docker compose logs api` ou `kubectl logs`.

## Campos

| Campo | Contrato |
| --- | --- |
| `timestamp` | Instante ISO 8601 em UTC |
| `level` | Nível explícito, incluindo `Information` |
| `message` | Mensagem renderizada e sanitizada |
| `traceId`, `spanId` | Contexto W3C de `Activity`; não são substituídos pelo correlation ID |
| `correlationId` | Identificador lógico propagado nas integrações |
| `route` | Modelo da rota, sem valores de parâmetros; `<unmatched>` quando desconhecida |
| `statusCode` | Status HTTP final no evento de conclusão |
| `durationMs` | Duração numérica em milissegundos, medida por relógio monotônico |
| `properties` | Metadados operacionais estruturados e sanitizados |

Campos sem contexto são `null`. Os campos da raiz são emitidos uma vez. Status e duração da requisição só são conhecidos no evento de conclusão. Eventos de SMTP registram a duração da entrega. O evento `HTTP request completed.` usa Information para 2xx/3xx, Warning para 4xx e Error para 5xx. Respostas 2xx de `/health`, `/health/live` e `/health/ready` usam Debug. Cancelamentos e desconexões ficam registrados com `outcome=aborted` e status operacional 499.

```json
{"timestamp":"2026-12-09T15:00:00+00:00","level":"Information","message":"HTTP request completed. Method: GET, Status: 200, Duration: 12.5, Outcome: completed","traceId":"4bf92f3577b34da6a3ce929d0e0e4736","spanId":"00f067aa0ba902b7","correlationId":"oficina-example-1","route":"api/v1/service-orders/track","statusCode":200,"durationMs":12.5,"properties":{"method":"GET","outcome":"completed"}}
```

## Entrada e propagação

1. Usar `X-Correlation-Id`, se válido.
2. Caso contrário, usar `X-Gateway-Request-Id`, se válido.
3. Sem identificador válido, gerar um UUID.

O valor deve ser único no cabeçalho e ter de 1 a 128 caracteres. O alfabeto permite letras ASCII, números, ponto, hífen, sublinhado, `+`, `/` e `=`. UUIDs válidos são preservados mesmo quando contêm sequências numéricas parecidas com documentos. Outros valores com CPF, CNPJ, espaços, vírgulas ou caracteres de controle são descartados. Use identificadores opacos sem dados pessoais. O identificador efetivo volta em `X-Correlation-Id`, inclusive em erros tratados, validações e falhas de autenticação.

```http
GET /health HTTP/1.1
X-Correlation-Id: oficina-example-1
```

O `ICorrelationContext` mantém o valor por fluxo assíncrono, restaura escopos aninhados e não depende de HTTP. SMTP recebe o mesmo valor no cabeçalho MIME `X-Correlation-Id`. Fora de um contexto de requisição, esse cabeçalho não é inventado.

O cliente HTTP nomeado `webhook` é registrado pela infraestrutura com propagação de correlação e métricas de falha. Futuros casos de uso de webhook devem obter esse cliente por:

```csharp
var client = httpClientFactory.CreateClient("webhook");
```

O handler substitui qualquer identificador colocado no pedido de saída pelo contexto atual; sem contexto, remove o cabeçalho. Ele consulta o contexto a cada envio, mesmo quando o `IHttpClientFactory` reutiliza handlers. `HttpClient` preserva a propagação W3C nativa de `traceparent`; correlation ID e trace ID são conceitos distintos.

## Proteção de dados

O formatter mascara formatos comuns de CPF, CNPJ, telefone e e-mail, inclusive e-mails com `%40`. A proteção se aplica a mensagens e propriedades aninhadas. Campos sensíveis são ocultados por nome ou sufixo, incluindo variações como `AccessToken`, `FullName` e `LicensePlate`. Os eventos da aplicação devem registrar somente metadados operacionais permitidos.

Exceções registram `failureType` e `exceptionChain`, com os tipos, métodos, linhas disponíveis e códigos de PostgreSQL, SMTP ou socket quando disponíveis. Mensagens de exceção, `Data` e caminhos de arquivos ficam fora do JSON.

Logs `Microsoft.*` e `System.*` usam `Framework event.` e uma lista permitida de metadados, incluindo `EventId.Id` e `EventId.Name`. A categoria `Microsoft.Hosting.Lifetime` preserva mensagens permitidas de inicialização, escuta e encerramento. Consultas EF mantêm o sensitive-data logging desabilitado.

A sanitização não muda os dados de negócio, os destinatários ou o conteúdo das mensagens enviadas. O `traceId` já publicado nos corpos de erro mantém seu significado anterior (`HttpContext.TraceIdentifier`). Para acompanhar a requisição nos logs, use `X-Correlation-Id`.

## Níveis de log

Na inicialização, a API lê `Logging:LogLevel`. Os padrões são Information para a aplicação e para `Microsoft.Hosting.Lifetime`, e Warning para `Microsoft` e `System`. Use `Logging__LogLevel__Default=Debug` para ajustar o nível geral ou `Logging__LogLevel__Oficina.Api.Observability.CorrelationMiddleware=Debug` no ambiente do processo para investigar a correlação e acompanhar as probes.

## Integração futura Gateway → Lambda → API

O workspace ainda não possui implementação da Lambda, Gateway ou webhook. O aceite real entre os três componentes permanece **pendente**; esta entrega valida API, SMTP e handler HTTP com testes locais sem serviços externos.

- **Gateway:** sobrescrever `X-Gateway-Request-Id` recebido do cliente com o `requestContext.requestId` real da integração. Registrar `requestId` e o `correlationId` efetivo em access logs JSON, sem corpo, query string, credenciais ou dados pessoais.
- **Lambda:** ler os headers e o `requestContext.requestId` do evento; aplicar a mesma precedência, validação e esquema JSON. Propagar `X-Correlation-Id` ao chamar a API e devolvê-lo na resposta. Não confundir `awsRequestId` da invocação com o `requestId` do Gateway. Desabilitar logs de payloads/eventos completos e qualquer modo que registre dados de entrada automaticamente.
- **Gateway sem Lambda no caminho:** encaminhar ambos os cabeçalhos à API e devolver o identificador efetivo da resposta da integração. A escolha/configuração do tipo de Gateway deverá permitir registrar esse mesmo valor; isso será validado na tarefa de infraestrutura.
- **Tracing:** preservar `traceparent` quando disponível. Cada operação poderá ter seu próprio span; o identificador comum obrigatório desta tarefa é `correlationId`.

A validação futura deverá enviar uma requisição pelo Gateway e localizar o mesmo `correlationId` nos seus access logs, na Lambda e na API, repetindo sem cabeçalho, com valor inválido e em respostas de erro. Cache de authorizer, caso adotado, não deve reutilizar contexto de correlação de outra requisição.

## Verificação

`dotnet test Oficina.sln` cobre o middleware, a saída JSON do stdout, os níveis configuráveis, os diagnósticos sanitizados e a propagação HTTP via `IHttpClientFactory`. Os testes de SMTP exercitam o transporte e usam um servidor local de teste para verificar a entrega, as credenciais e o pedido de STARTTLS.

## OpenTelemetry no New Relic

A Oficina API exporta traces, métricas e logs por OTLP HTTP/protobuf para `https://otlp.nr-data.net:443`. Os três sinais levam `service.name=oficina-api`, `deployment.environment` e `service.version`. O log JSON sanitizado também é escrito no stdout. Para autenticar, use uma chave de ingestão da conta New Relic no header `api-key`. [Configuração do endpoint OTLP](https://docs.newrelic.com/docs/opentelemetry/best-practices/opentelemetry-otlp/)

| Configuração | Desenvolvimento e LocalStack | Deploy no EKS da AWS |
| --- | --- | --- |
| `Telemetry__Environment` | `local` | `prod` |
| `Telemetry__ExportEnabled` | `false` por padrão. Use `true` para enviar. | `true` |
| `Telemetry__ApiKey` | Chave de ingestão no `.env` local ou no Secret `oficina-secrets` | Chave de ingestão no Secret referenciado pelo Deployment |
| `Telemetry__ServiceVersion` | `dev` para build local. O deploy do LocalStack injeta o digest da imagem publicada. | O mesmo digest `sha256:…` usado no campo `image` do Deployment |

Se a exportação for ativada sem a chave, a aplicação falha na inicialização com o nome da configuração ausente. Alterações nas variáveis exigem reiniciar a API. Em uma rotação de chave no Kubernetes, atualize o Secret e execute `kubectl -n oficina rollout restart deployment/oficina-api`.

### Desenvolvimento e LocalStack

Para `dotnet run` ou Docker Compose, defina `Telemetry__ExportEnabled=true` e a chave em `Telemetry__ApiKey` no `.env` local. Use `false` para desligar os três exportadores e continuar recebendo os logs JSON no stdout.

No LocalStack, disponibilize `Telemetry__ApiKey` no ambiente da sessão e execute os comandos a partir da raiz. O script resolve a tag usando o Docker Hub autenticado e aplica tanto a referência imutável da imagem quanto `service.version` a partir desse digest. O CD efêmero mantém a exportação desligada.

```powershell
./k8s/scripts/create-secrets.ps1
./k8s/scripts/deploy-api.ps1 -ImageTag latest -ExportTelemetry
```

Para desligar a exportação no LocalStack, execute o mesmo deploy sem `-ExportTelemetry`.

### Deploy no EKS da AWS

Após provisionar o cluster e o banco, injete a chave de ingestão em `oficina-secrets` por meio do gerenciador de secrets do deploy. Renderize a imagem e `Telemetry__ServiceVersion` a partir do mesmo digest publicado. A configuração abaixo é um trecho do container `api` no Deployment. Substitua `<registry>/<repositorio>` e as duas ocorrências de `<digest>` pelos valores do deploy. Use a base em `k8s/base` para os demais recursos e preserve a configuração da aplicação, do banco e do registry exigida pelo ambiente.

```yaml
containers:
  - name: api
    image: <registry>/<repositorio>@sha256:<digest>
    env:
      - name: Telemetry__Environment
        value: prod
      - name: Telemetry__ExportEnabled
        value: "true"
      - name: Telemetry__ServiceVersion
        value: sha256:<digest>
      - name: Telemetry__ApiKey
        valueFrom:
          secretKeyRef:
            name: oficina-secrets
            key: Telemetry__ApiKey
```

### Verificar a ingestão

1. Gere tráfego para dois endpoints da API, incluindo uma leitura do PostgreSQL. Aguarde o envio do lote de métricas e execute a consulta no New Relic. A latência é exibida em segundos e as rotas são agrupadas pelo método e pelo template, inclusive quando os IDs nas requisições variam.
2. No trace da leitura, confirme o span filho com `db.system.name = 'postgresql'`. Procure o log com o mesmo `traceId`. O `spanId` identifica o span associado ao log, e o `correlationId` permite buscar o identificador da resposta HTTP.
3. Com tráfego em produção e no ambiente local, confirme os valores `prod` e `local` na consulta. Desligue a exportação local e gere novas requisições. Confira que elas continuam produzindo logs no stdout e que novos dados de uma instância local isolada deixam de chegar ao New Relic.

```sql
FROM Metric
SELECT percentile(`http.server.request.duration`, 50, 95)
WHERE `service.name` = 'oficina-api' AND `http.route` IS NOT NULL
FACET `deployment.environment`, `http.request.method`, `http.route`
SINCE 30 minutes ago
LIMIT MAX
```

## OBS-3 — Métricas de negócio e integrações

O `Meter` `Oficina.Business` utiliza `System.Diagnostics.Metrics`. A configuração OpenTelemetry existente registra seus instrumentos e exporta métricas com temporalidade Delta e histograma exponencial. Os recursos `service.name`, `service.version` e `deployment.environment` são compartilhados com os demais sinais.

| Nome | Instrumento | Unidade | Dimensões específicas |
| --- | --- | --- | --- |
| `oficina.service_order.created` | Counter | `{order}` (OS) | — |
| `oficina.service_order.status.duration` | Histogram | `s` (segundos) | `status` |
| `oficina.service_order.processing.failures` | Counter | `{failure}` (falhas) | `use_case`, `reason` |
| `oficina.integration.failures` | Counter | `{failure}` (falhas) | `integration`, `reason` |

### Criação e permanência em status

Os eventos `ServiceOrderCreated` e `ServiceOrderStatusChanged` são emitidos pela entidade. O `AppDbContext` registra suas medições após a gravação bem-sucedida e consome os eventos pendentes. As duas formas de abertura incrementam o contador uma vez por OS persistida. Se uma etapa posterior do caso de uso falhar, a criação já persistida continua contabilizada.

O campo persistido `StatusEnteredAt` contém o instante UTC de entrada no status. A diferença entre esse instante e a transição de saída determina a duração, incluindo dias e horas entre requisições ou reinícios. A migration usa `CreatedAt` para OS em `Created` e o último registro do histórico quando ele corresponde ao status atual e possui uma data válida. Se o instante for desconhecido, a primeira saída desse status é omitida. A partir da próxima entrada, as medições seguem normalmente. Durações negativas devido a inconsistências de relógio também são omitidas.

| Valor de `status` | Intervalo |
| --- | --- |
| `InDiagnosis` | Entrada no diagnóstico até a solicitação de aprovação |
| `InExecution` | Entrada em execução até finalização ou solicitação de reaprovação |
| `Finalized` | Finalização até entrega |

A abertura com itens transita de `Created` diretamente para `AwaitingApproval`. As etapas intermediárias registradas no histórico não produzem amostras de diagnóstico. A reaprovação encerra o período de execução em curso e a aprovação seguinte inicia um novo período. Uma atualização sem mudança de status não gera amostra. O controle de concorrência protege o status e sua data de entrada de atualizações conflitantes.

Os contadores refletem as operações observadas e exportadas pela API a partir desta entrega. Como métricas operacionais, dependem da disponibilidade do processo e do exportador.

### Falhas

`oficina.service_order.processing.failures` registra uma exceção propagada por execução dos casos de uso de OS, incluindo consultas, com o nome fixo da classe em `use_case`. Os motivos possíveis são `invalid_transition`, `not_found`, `insufficient_stock`, `conflict`, `validation`, `invalid_operation`, `timeout` e `unexpected`. O motivo `invalid_transition` identifica rejeições de mudança de status no domínio. Regras de edição e pré-condições dos casos de uso registram `validation` (HTTP 400). Recursos ausentes registram `not_found` (HTTP 404), e conflitos de concorrência registram `conflict` (HTTP 409). Uma rejeição de orçamento pelo cliente é uma transição válida. Cancelamentos solicitados pelo cliente e resultados de busca normalmente vazios ficam fora do contador.

`oficina.integration.failures` registra cada tentativa malsucedida de integração externa. Um erro de integração que interrompa um caso de uso pode aparecer nos dois contadores, cada um descrevendo sua própria operação. Falhas SMTP tratadas pelo fluxo de notificação permanecem visíveis no contador de integração.

| `integration` | Valores possíveis de `reason` |
| --- | --- |
| `smtp` | `configuration`, `invalid_message`, `timeout`, `connection`, `authentication`, `smtp_error` |
| `database` | `connection`, `authentication`, `constraint`, `timeout`, `command_error` |
| `webhook` | `http_4xx`, `http_5xx`, `http_non_success`, `timeout`, `connection`, `authentication`, `http_error` |

O banco é instrumentado nos interceptadores de comandos e abertura de conexão EF Core. O cliente `webhook` possui timeout de 100 segundos para receber a resposta HTTP, distinguindo timeout de cancelamento do chamador. A integração funcional de webhook ainda depende da implementação do fluxo correspondente. A instrumentação está disponível para esse futuro cliente e é exercitada com respostas simuladas nos testes. Nenhuma dimensão contém identificadores de clientes, OS, URLs, destinatários ou mensagens de exceção.

### Consultas NRQL e verificação de ingestão

Habilite a exportação no ambiente local conforme OBS-2 e execute as migrations antes de gerar tráfego. Abra uma OS simples e outra com itens, percorra diagnóstico, aprovação, execução, finalização e entrega, e tente uma transição inválida. Para falhas de integração, use um ambiente isolado com SMTP ou banco indisponível e o cliente nomeado `webhook` dirigido a um servidor de teste que devolva erro HTTP. Aguarde o lote OTLP e consulte as métricas.

Volume diário de OS:

```sql
FROM Metric SELECT sum(`oficina.service_order.created`)
WHERE `service.name` = 'oficina-api'
FACET `deployment.environment`
SINCE 7 days ago TIMESERIES 1 day
```

Tempo por status em segundos:

```sql
FROM Metric SELECT percentile(`oficina.service_order.status.duration`, 50, 95)
WHERE `service.name` = 'oficina-api'
FACET `deployment.environment`, status
SINCE 1 day ago
```

Falhas no processamento de OS:

```sql
FROM Metric SELECT sum(`oficina.service_order.processing.failures`)
WHERE `service.name` = 'oficina-api'
FACET `deployment.environment`, use_case, reason
SINCE 1 day ago
```

Falhas nas integrações:

```sql
FROM Metric SELECT sum(`oficina.integration.failures`)
WHERE `service.name` = 'oficina-api'
FACET `deployment.environment`, integration, reason
SINCE 1 day ago
```

As consultas permitem confirmar os nomes e as dimensões após a ingestão. Também é possível facetar `service.version`. Os testes locais verificam valores e dimensões com `MeterListener`, agregação pelos instrumentos OpenTelemetry e o envio dos quatro nomes via OTLP HTTP/protobuf com um transportador simulado. Referência de agregação e temporalidade no [New Relic](https://docs.newrelic.com/docs/opentelemetry/best-practices/opentelemetry-otlp/).
