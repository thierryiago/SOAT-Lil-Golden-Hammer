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

Campos sem contexto são `null`. Status e duração da requisição só são conhecidos no evento de conclusão; eventos de SMTP possuem a duração da entrega. O evento `HTTP request completed.` ocorre uma vez por requisição: Information para 2xx/3xx, Warning para 4xx e Error para 5xx. Cancelamentos/desconexões possuem `outcome=aborted` e status operacional 499 somente no log; a API não tenta enviar uma resposta 499.

```json
{"timestamp":"2026-12-09T15:00:00+00:00","level":"Information","message":"HTTP request completed. Method: GET, Status: 200, Duration: 12.5, Outcome: completed","traceId":"4bf92f3577b34da6a3ce929d0e0e4736","spanId":"00f067aa0ba902b7","correlationId":"oficina-example-1","route":"/health","statusCode":200,"durationMs":12.5,"properties":{"method":"GET","outcome":"completed"}}
```

## Entrada e propagação

1. Usar `X-Correlation-Id`, se válido.
2. Caso contrário, usar `X-Gateway-Request-Id`, se válido.
3. Sem identificador válido, gerar um UUID.

O valor deve ser único no cabeçalho, ter de 1 a 128 caracteres e conter apenas letras ASCII, números, ponto, hífen ou sublinhado. Valores com CPF, espaços, vírgulas ou controles são descartados sem registrar seu conteúdo. Identificadores devem ser opacos: nunca use nomes, documentos ou outros dados pessoais. O identificador efetivo volta em `X-Correlation-Id`, inclusive em erros tratados, validações e falhas de autenticação.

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

O formatter é a fronteira de escrita para todos os eventos. Mascara CPF numérico/formatado como `[CPF]` e e-mail como `[EMAIL]`, inclusive em mensagens, coleções e propriedades aninhadas. Campos de documentos, dados pessoais, payloads, URLs, cabeçalhos e credenciais são integralmente ocultados. O render da mensagem usa propriedades já sanitizadas. Exceções contribuem somente com `failureType`, nunca mensagem, stack trace, `Data` ou exceções internas.

Logs `Microsoft.*` e `System.*` são limitados a Warning ou superior e saem como `Framework event.`, com uma lista permitida de metadados (`SourceContext`, `EventId` e campos operacionais de correlação). Assim, SQL, URLs e mensagens de terceiros não expõem valores arbitrários. Consultas EF não habilitam sensitive-data logging. Eventos próprios não devem receber entidades, nomes, telefones, placas, payloads ou segredos; registrar apenas identificadores operacionais, estados e tipos de falha.

A sanitização não muda os dados de negócio, os destinatários ou o conteúdo das mensagens enviadas. O `traceId` já publicado nos corpos de erro mantém seu significado anterior (`HttpContext.TraceIdentifier`). Para acompanhar a requisição nos logs, use `X-Correlation-Id`.

## Integração futura Gateway → Lambda → API

O workspace ainda não possui implementação da Lambda, Gateway ou webhook. O aceite real entre os três componentes permanece **pendente**; esta entrega valida API, SMTP e handler HTTP com testes locais sem serviços externos.

- **Gateway:** sobrescrever `X-Gateway-Request-Id` recebido do cliente com o `requestContext.requestId` real da integração. Registrar `requestId` e o `correlationId` efetivo em access logs JSON, sem corpo, query string, credenciais ou dados pessoais.
- **Lambda:** ler os headers e o `requestContext.requestId` do evento; aplicar a mesma precedência, validação e esquema JSON. Propagar `X-Correlation-Id` ao chamar a API e devolvê-lo na resposta. Não confundir `awsRequestId` da invocação com o `requestId` do Gateway. Desabilitar logs de payloads/eventos completos e qualquer modo que registre dados de entrada automaticamente.
- **Gateway sem Lambda no caminho:** encaminhar ambos os cabeçalhos à API e devolver o identificador efetivo da resposta da integração. A escolha/configuração do tipo de Gateway deverá permitir registrar esse mesmo valor; isso será validado na tarefa de infraestrutura.
- **Tracing:** preservar `traceparent` quando disponível. Cada operação poderá ter seu próprio span; o identificador comum obrigatório desta tarefa é `correlationId`.

A validação futura deverá enviar uma requisição pelo Gateway e localizar o mesmo `correlationId` nos seus access logs, na Lambda e na API, repetindo sem cabeçalho, com valor inválido e em respostas de erro. Cache de authorizer, caso adotado, não deve reutilizar contexto de correlação de outra requisição.

## Verificação

`dotnet test Oficina.sln` cobre o middleware, precedência/validação, trace context, tempos, falhas/cancelamentos, concorrência, sanitização do JSON final, a query pública de acompanhamento, SMTP substituível e propagação HTTP via `IHttpClientFactory` sem rede externa.
