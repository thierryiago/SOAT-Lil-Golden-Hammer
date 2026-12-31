# RFC-004 — Observabilidade

## Status

Aceita

## Contexto

A operação precisa acompanhar latência, erros HTTP, uso de CPU e memória, disponibilidade e falhas no processamento de ordens de serviço. Uma investigação pode passar pelo API Gateway, pela Lambda, pela API e por uma integração de banco ou de e-mail. A telemetria precisa correlacionar esses eventos e preservar os dados pessoais dos clientes. [Guia de observabilidade da aplicação](../observability.md)

## Proposta

Instrumentar a API .NET com OpenTelemetry e exportar traces, métricas e logs estruturados via OTLP para o New Relic. Manter logs JSON sanitizados no stdout. Usar `correlationId`, `traceId` e `spanId` para investigação, com atributos de serviço, ambiente e versão para distinguir origens. A exportação é configurável e fica desligada no CD efêmero.

O plano prevê a extensão do New Relic na Lambda e a integração Kubernetes para métricas do cluster. Os dashboards e alertas devem abranger latência, erros, uptime, volume de ordens, tempo por status e falhas de processamento e integração. CPF, e-mail, tokens e segredos ficam fora da telemetria exportada. [Guia de configuração OTLP](../observability.md#opentelemetry-no-new-relic) · [OBS-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/175)

## Alternativas

1. OpenTelemetry na API com New Relic como destino.
2. Datadog com OpenTelemetry como alternativa de plataforma.
3. Pilha autogerenciada com Prometheus e Grafana, complementada por armazenamento de logs e traces.

## Prós e contras

| Opção | Prós | Contras |
| --- | --- | --- |
| OpenTelemetry e New Relic | Padroniza a instrumentação e reúne análise dos sinais, dashboards e alertas em um serviço gerenciado. | Exige controlar a ingestão e manter configuração de credenciais, consultas e alertas da plataforma. |
| OpenTelemetry e Datadog | Mantém a instrumentação padronizada e oferece integração gerenciada. | Exige outra configuração de ingestão, dashboards, alertas e avaliação de custo para o projeto. |
| Pilha autogerenciada | Dá controle sobre retenção, armazenamento e operação dos dados. | Consome recursos de infraestrutura e exige manter a disponibilidade dos próprios componentes de observabilidade. |

## Decisão

Manter New Relic como destino e OpenTelemetry como padrão da API, conforme o plano e a integração já incorporada. A extensão da Lambda, a coleta do cluster e os dashboards e alertas têm entregas próprias. Formalizar o padrão permanente de logs JSON e correlação no ADR 0007. [LAMBDA-5](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/5) · [INFRA-5](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/5) · [ARQ-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/184)
