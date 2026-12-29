# Relatório — backlog da Fase 3

Milestone `Fase 3 - Tech Challenge` nos 4 repositórios.

## Aplicação (repositório atual) — `thierryiago/SOAT-Fase-1-Lil-Golden-Hammer`

| ID do plano | Número | Título | Labels | Link |
|---|---|---|---|---|
| ORG-1 | #167 | [ORG-1] Organizar os 4 repositórios, branches e proteções | `fase-3`, `ci`, `security` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/167 |
| ORG-2 | #168 | [ORG-2] Retirar o Terraform da aplicação após a migração | `fase-3`, `terraform`, `tech-debt` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/168 |
| AUTH-1 | #169 | [AUTH-1] Aceitar o JWT do cliente emitido pela Lambda | `fase-3`, `api`, `security` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/169 |
| AUTH-2 | #170 | [AUTH-2] Proteger as rotas sensíveis com autenticação por CPF | `fase-3`, `api`, `security` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/170 |
| AUTH-3 | #171 | [AUTH-3] Restringir a emissão do token administrativo | `fase-3`, `api`, `security` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/171 |
| OBS-1 | #172 | [OBS-1] Logs estruturados em JSON com correlação entre requisições | `fase-3`, `observability`, `api` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/172 |
| OBS-2 | #173 | [OBS-2] Instrumentar a API com OpenTelemetry enviando ao New Relic | `fase-3`, `observability`, `api` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/173 |
| OBS-3 | #174 | [OBS-3] Métricas de negócio das ordens de serviço | `fase-3`, `observability`, `domain` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/174 |
| OBS-4 | #175 | [OBS-4] Dashboards e alertas como código no New Relic | `fase-3`, `observability`, `terraform` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/175 |
| OBS-5 | #176 | [OBS-5] Health checks e uptime | `fase-3`, `observability`, `kubernetes` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/176 |
| DBM-1 | #177 | [DBM-1] Revisar o modelo relacional, índices e constraints | `fase-3`, `database`, `tech-debt` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/177 |
| DBM-2 | #178 | [DBM-2] Justificativa formal do banco e diagramas ER | `fase-3`, `docs`, `database` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/178 |
| PIPE-1 | #179 | [PIPE-1] Overlays Kustomize por ambiente | `fase-3`, `kubernetes` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/179 |
| PIPE-2 | #180 | [PIPE-2] CD para hml e prod na AWS Academy | `fase-3`, `ci`, `cd`, `kubernetes` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/180 |
| ARQ-1 | #181 | [ARQ-1] Diagrama de componentes com a visão de nuvem | `fase-3`, `docs`, `delivery` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/181 |
| ARQ-2 | #182 | [ARQ-2] Diagramas de sequência: autenticação por CPF e abertura de OS | `fase-3`, `docs`, `delivery` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/182 |
| ARQ-3 | #183 | [ARQ-3] RFCs das decisões técnicas | `fase-3`, `docs`, `architecture` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/183 |
| ARQ-4 | #184 | [ARQ-4] ADRs das decisões arquiteturais permanentes | `fase-3`, `docs`, `architecture` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/184 |
| ENT-1 | #185 | [ENT-1] README da aplicação para a Fase 3 | `fase-3`, `docs`, `delivery` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/185 |
| ENT-2 | #186 | [ENT-2] Collection e Swagger com o fluxo de autenticação por CPF | `fase-3`, `api`, `docs` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/186 |
| ENT-3 | #187 | [ENT-3] Roteiro e gravação do vídeo (até 15 min) | `fase-3`, `delivery` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/187 |
| ENT-4 | #188 | [ENT-4] PDF de entrega | `fase-3`, `delivery` | https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer/issues/188 |

## Infraestrutura Kubernetes — `thierryiago/SOAT-Oficina-Infra-K8s`

| ID do plano | Número | Título | Labels | Link |
|---|---|---|---|---|
| INFRA-1 | #1 | [INFRA-1] Estruturar o repositório a partir do infra/ da Fase 2 | `fase-3`, `terraform` | https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/1 |
| INFRA-2 | #2 | [INFRA-2] Feature flag de provedor: LocalStack ou AWS Academy | `fase-3`, `terraform`, `architecture` | https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/2 |
| INFRA-3 | #3 | [INFRA-3] Ambientes de homologação e produção da infraestrutura | `fase-3`, `terraform`, `cd` | https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/3 |
| INFRA-4 | #4 | [INFRA-4] API Gateway HTTP na frente da aplicação | `fase-3`, `terraform`, `api-gateway`, `security` | https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/4 |
| INFRA-5 | #5 | [INFRA-5] Integração do cluster com o New Relic | `fase-3`, `kubernetes`, `observability` | https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/5 |
| INFRA-6 | #6 | [INFRA-6] CI/CD do repositório de infraestrutura Kubernetes | `fase-3`, `ci`, `cd`, `terraform` | https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/6 |
| INFRA-7 | #7 | [INFRA-7] README do repositório de infraestrutura Kubernetes | `fase-3`, `docs`, `delivery` | https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/7 |

## Infraestrutura do banco — `thierryiago/SOAT-Oficina-Infra-DB`

| ID do plano | Número | Título | Labels | Link |
|---|---|---|---|---|
| RDS-1 | #1 | [RDS-1] Estruturar o repositório com o Terraform do RDS | `fase-3`, `terraform`, `database` | https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/1 |
| RDS-2 | #2 | [RDS-2] Bancos por ambiente e entrega das credenciais | `fase-3`, `database`, `security` | https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/2 |
| RDS-3 | #3 | [RDS-3] Parâmetros, backup e performance do PostgreSQL | `fase-3`, `database`, `terraform` | https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/3 |
| RDS-4 | #4 | [RDS-4] CI/CD do repositório de banco | `fase-3`, `ci`, `cd`, `terraform` | https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/4 |
| RDS-5 | #5 | [RDS-5] README do repositório de banco | `fase-3`, `docs`, `delivery`, `database` | https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/5 |

## Lambda de autenticação — `thierryiago/SOAT-Oficina-Lambda-Auth`

| ID do plano | Número | Título | Labels | Link |
|---|---|---|---|---|
| LAMBDA-1 | #1 | [LAMBDA-1] Estrutura do projeto da function de autenticação | `fase-3`, `serverless` | https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/1 |
| LAMBDA-2 | #2 | [LAMBDA-2] Validar o CPF e consultar o cliente na base | `fase-3`, `serverless`, `database`, `security` | https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/2 |
| LAMBDA-3 | #3 | [LAMBDA-3] Gerar e devolver o JWT do cliente | `fase-3`, `serverless`, `security` | https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/3 |
| LAMBDA-4 | #4 | [LAMBDA-4] Terraform da function e rota no API Gateway | `fase-3`, `terraform`, `serverless`, `api-gateway` | https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4 |
| LAMBDA-5 | #5 | [LAMBDA-5] Observabilidade da function | `fase-3`, `observability`, `serverless` | https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/5 |
| LAMBDA-6 | #6 | [LAMBDA-6] CI/CD da function | `fase-3`, `ci`, `cd`, `serverless` | https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/6 |
| LAMBDA-7 | #7 | [LAMBDA-7] README do repositório da Lambda | `fase-3`, `docs`, `delivery` | https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/7 |
| LAMBDA-8 | #8 | [LAMBDA-8] (Opcional) Notificações serverless | `fase-3`, `serverless` | https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/8 |

Issues criadas nesta execução: 42 de 42.

## Já existia, foi pulado ou falhou

- Branches não protegidas por este script (rode com -ProtegerBranches ou faça na ORG-1).
