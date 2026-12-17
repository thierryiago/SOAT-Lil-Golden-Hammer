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

Futuros clientes de webhook devem ser registrados no composition root com:

```csharp
builder.Services.AddHttpClient("webhook")
    .AddCorrelationPropagation(); // namespace Oficina.Infrastructure.Observability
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
