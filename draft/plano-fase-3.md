# Plano de desenvolvimento — Tech Challenge Fase 3

> Gerado em 2026-11-09 a partir do enunciado da Fase 3 (`13SOAT - Fase 3 - Tech Challenge.pdf`), da `main` (`e80f302`) e do estado do GitHub (milestone `Fase 2 - Tech Challenge` com 45 issues fechadas e nenhuma aberta).

## 1. Situação atual × enunciado

| Requisito da Fase 3 | Situação na `main` | Gap |
|---|---|---|
| API Gateway (controle e roteamento) | Não existe. A API é exposta por Service `LoadBalancer` (pendente no k3d, acesso por port-forward). | Tudo. |
| Rotas sensíveis protegidas por CPF | JWT técnico único: `POST /api/v1/auth/token` é **anônimo** e emite token `oficina-admin` para qualquer um. `track`, `track?document=` e `approveBudget`/`rejectBudget` são anônimos. | Token de cliente, políticas por perfil, ownership e proteção do emissor admin. |
| Function serverless (validar CPF, consultar cliente e status, gerar JWT) | `Customer` já tem `Document` (CPF/CNPJ validado) e `IsActive`, base para a consulta. | A function inteira. |
| 4 repositórios com CI/CD e deploy automático | Um repositório com aplicação + `infra/` + `k8s/`. Esteira `CI → Publish (Docker Hub) → CD` só na `main`, com CD num LocalStack efêmero no runner. | Separar em 4 repositórios, cada um com CI/CD próprio. |
| `main` protegida, PR obrigatório, deploy automático | `main` **sem proteção**, sem branch `develop`, sem environments. | Tudo. |
| Banco gerenciado, cluster com escalabilidade, Terraform | PostgreSQL 16 (RDS), EKS e HPA via Terraform, **só no LocalStack** (ADR 0003): provider com `test`/`test` fixo e IAM roles criadas pelo Terraform (incompatível com o Academy). | Feature flag LocalStack/AWS Academy e uso do `LabRole`. |
| Observabilidade (Datadog/New Relic): latência, CPU/memória, health/uptime, alertas de falha de OS, logs JSON com correlação | Nada além de `/health/live` e `/health/ready` e do endpoint de tempo médio de execução (`MetricsController`). Logs em texto. | Tudo. |
| Dashboards: volume diário de OS, tempo médio por status, erros de integração | O histórico de status já registra as transições (base para o tempo por status). | Métricas, dashboards e alertas. |
| Modelagem do banco documentada e justificada, com ER | Diagrama Mermaid no README. `AppDbContext` declara **um único índice** (`ServiceOrderId`). Sem justificativa formal. | Índices/constraints, justificativa e ER. |
| Diagramas de componentes e de sequência, RFCs, ADRs | ADRs 0001–0003 e diagramas de componentes, infraestrutura e deploy da Fase 2. Sem RFCs nem diagramas de sequência. | Atualizar componentes; criar sequência, RFCs e ADRs novos. |
| README por repositório, vídeo, PDF com `soat-architecture` nos 4 | README da Fase 2 neste repositório. | 3 READMEs novos, atualização deste, vídeo e PDF. |

## 2. Decisões

| Decisão | Escolha |
|---|---|
| Nuvem | **AWS Academy (Learner Lab, `us-east-1`)**, com a feature flag `cloud_provider` (`localstack` \| `aws`) no `terraform.tfvars` dos três repositórios com Terraform. |
| Observabilidade | **New Relic** (plano gratuito permanente), com **OpenTelemetry** na API e a extension do New Relic na Lambda. |
| Repositórios | O repositório atual vira o da **aplicação**. Novos: `SOAT-Oficina-Lambda-Auth`, `SOAT-Oficina-Infra-K8s` e `SOAT-Oficina-Infra-DB` (nomes ajustáveis no script). |
| Ambientes e branches | **Um único ambiente, produção** (mudança de escopo em 11/11). `main` → deploy em produção; `develop` é só integração, sem deploy. As duas protegidas, com PR obrigatório. |
| Issues | Cada issue no repositório onde o trabalho acontece, com a label `fase-3` e a milestone `Fase 3 - Tech Challenge` replicadas nos quatro. |

Propostas minhas, a confirmar nas RFCs (ARQ-3):

- **API Gateway HTTP (v2)** da AWS, com o stage `prod`: rota `POST /auth/cpf` para a Lambda e `ANY /{proxy+}` para o load balancer da API.
- **JWT HS256** emitido pela Lambda e validado pela própria API (mesmos `iss`, `aud` e chave, guardada no SSM). O authorizer JWT nativo do API Gateway exige JWKS (chave assimétrica) e fica como alternativa na RFC.
- **Ambiente único de produção**: um cluster EKS com a aplicação no namespace `oficina`, um RDS com o banco `oficina`, o stage `prod` no API Gateway e o alias `prod` na Lambda.
- **O que roda em cada gatilho:**

| Repositório | PR (para `develop` ou `main`) | Push na `main` (produção) |
|---|---|---|
| Infra Kubernetes | plan + apply efêmero no LocalStack do runner | apply na AWS Academy (com aprovação) |
| Infra do banco | plan + apply efêmero no LocalStack do runner | apply na AWS Academy (com aprovação) |
| Lambda | build, testes, plan e deploy efêmero no LocalStack | deploy no alias `prod` na AWS (com aprovação) |
| Aplicação | CI + e2e no LocalStack | deploy no namespace `oficina` (com aprovação) |

### Consequências do AWS Academy
- **IAM:** não dá para criar roles. EKS, node group e Lambda usam o `LabRole`. Com `cloud_provider = "localstack"`, as roles continuam sendo criadas pelo Terraform.
- **Credenciais:** `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` e `AWS_SESSION_TOKEN` expiram a cada ~4h. Todo deploy na AWS começa com `aws sts get-caller-identity` e falha com mensagem clara. A renovação é documentada (`gh secret set ... --env prod`) nos 4 repositórios.
- **Lab parado:** os recursos continuam consumindo crédito e os deploys falham. O "link do deploy ativo" só vale com o lab iniciado. Isso vai registrado no README e na RFC-001.
- **Custo:** um cluster e um RDS, só para produção, e `terraform destroy` depois de cada demo.

## 3. O que vai para cada repositório

| Repositório | Conteúdo | Vem de |
|---|---|---|
| `SOAT-Lil-Golden-Hammer` (aplicação) | API .NET, testes, Dockerfile, docker-compose, `k8s/` (overlays `localstack` e `aws`), `observability/` (Terraform do New Relic), docs, RFCs e ADRs | Repositório atual, sem `infra/` ([ORG-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/168)) |
| `SOAT-Oficina-Infra-K8s` | Bootstrap do state, VPC, subnets, IAM/`LabRole`, EKS, node group, API Gateway e integração do New Relic com o cluster | `infra/` (exceto `rds.tf`) |
| `SOAT-Oficina-Infra-DB` | RDS PostgreSQL, parameter group e parâmetros SSM | `infra/rds.tf` |
| `SOAT-Oficina-Lambda-Auth` | Function .NET de autenticação por CPF, testes, Dockerfile local e Terraform da function e da rota | Novo |

Os repositórios se ligam por `terraform_remote_state` no mesmo bucket S3: banco e Lambda leem a rede e o gateway do repositório de infraestrutura Kubernetes, e a Lambda lê o banco. A aplicação lê o SSM.

### Feature flag LocalStack × AWS Academy (16/11)

Os deploys passam a ir de fato para a AWS Academy, mas todos os repositórios continuam capazes de usar o LocalStack, escolhendo o provedor por flag. O acompanhamento fica na [ORG-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/190).

- **Terraform:** variável `cloud_provider` (`localstack` | `aws`) no `terraform.tfvars`. Com `localstack`, endpoints do LocalStack e credenciais `test`/`test`. Com `aws`, credenciais do Learner Lab, nenhum endpoint customizado e `LabRole` no lugar das IAM roles.
- **Backend:** S3 parcial por provedor (`backend/localstack.s3.tfbackend` e `backend/aws.s3.tfbackend`), com o bucket da AWS criado pelo bootstrap da INFRA-8.
- **GitHub Actions:** a variável de repositório `CLOUD_PROVIDER` (padrão `aws`) decide o destino do deploy da `main`, com override no `workflow_dispatch`. Os PRs sempre validam no LocalStack, que serve também de fallback quando as credenciais do lab expiraram.
- **Código:** nenhum endpoint fixo. O SDK e o AWS CLI usam a cadeia padrão de credenciais e o `AWS_ENDPOINT_URL` no LocalStack.
- **Referência:** o SOAT-Oficina-Infra-DB já implementa o padrão desde a RDS-1. Falta validá-lo com `apply` real no Learner Lab (RDS-6).

Issues novas: INFRA-8, INFRA-9, INFRA-10, RDS-6, LAMBDA-9, PIPE-3 e ORG-3. As existentes ganharam critérios de aceite e um comentário apontando para a ORG-3.

## 4. Issues

Convenção: prefixo por épico no título, label `fase-3` + labels de área, milestone `Fase 3 - Tech Challenge` em cada repositório. Labels novas: `fase-3`, `api-gateway`, `serverless`, `observability` e `database`. As labels de área da Fase 2 são replicadas nos repositórios novos conforme o uso. Nas dependências, `(app)`, `(infra-k8s)`, `(infra-db)` e `(lambda)` indicam issue de outro repositório.

### Infraestrutura Kubernetes — `thierryiago/SOAT-Oficina-Infra-K8s`

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [INFRA-1](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/1) | Estruturar o repositório a partir do infra/ da Fase 2 | `terraform` | [ORG-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/167) (app) |
| [INFRA-2](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/2) | Feature flag de provedor: LocalStack ou AWS Academy | `terraform`, `architecture` | [INFRA-1](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/1) |
| [INFRA-3](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/3) | Ambiente de produção e validação no LocalStack | `terraform`, `cd` | [INFRA-2](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/2) |
| [INFRA-4](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/4) | API Gateway HTTP na frente da aplicação | `terraform`, `api-gateway`, `security` | [INFRA-2](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/2) |
| [INFRA-5](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/5) | Integração do cluster com o New Relic | `kubernetes`, `observability` | [INFRA-3](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/3) |
| [INFRA-6](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/6) | CI/CD do repositório de infraestrutura Kubernetes | `ci`, `cd`, `terraform` | [INFRA-3](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/3), [ORG-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/167) (app) |
| [INFRA-7](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/7) | README do repositório de infraestrutura Kubernetes | `docs`, `delivery` | [INFRA-4](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/4), [INFRA-5](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/5), [INFRA-6](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/6) |
| [INFRA-8](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/8) | Bootstrap do state e backends S3 por provedor | `terraform` | [INFRA-1](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/1) |
| [INFRA-9](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/9) | Rede e EKS prontos para a AWS real | `terraform`, `kubernetes` | [INFRA-2](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/2), [INFRA-8](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/8) |
| [INFRA-10](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/10) | Acesso ao cluster por provedor: kubeconfig e providers kubernetes/helm | `kubernetes`, `terraform` | [INFRA-9](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/9) |

### Infraestrutura do banco — `thierryiago/SOAT-Oficina-Infra-DB`

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [RDS-1](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/1) | Estruturar o repositório com o Terraform do RDS | `terraform`, `database` | [INFRA-1](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/1) (infra-k8s), [INFRA-2](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/2) (infra-k8s) |
| [RDS-2](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/2) | Banco de produção e entrega das credenciais | `database`, `security` | [RDS-1](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/1) |
| [RDS-3](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/3) | Parâmetros, backup e performance do PostgreSQL | `database`, `terraform` | [RDS-1](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/1) |
| [RDS-4](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/4) | CI/CD do repositório de banco | `ci`, `cd`, `terraform` | [RDS-1](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/1), [INFRA-6](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/6) (infra-k8s) |
| [RDS-5](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/5) | README do repositório de banco | `docs`, `delivery`, `database` | [RDS-2](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/2), [RDS-4](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/4), [DBM-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/178) (app) |
| [RDS-6](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/9) | Validar o banco na AWS Academy e ajustar o que o LocalStack não cobra | `terraform`, `database` | [INFRA-8](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/8) (infra-k8s), [INFRA-9](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/9) (infra-k8s) |

### Lambda de autenticação — `thierryiago/SOAT-Oficina-Lambda-Auth`

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [LAMBDA-1](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/1) | Estrutura do projeto da function de autenticação | `serverless` | [ORG-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/167) (app) |
| [LAMBDA-2](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/2) | Validar o CPF e consultar o cliente na base | `serverless`, `database`, `security` | [LAMBDA-1](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/1) |
| [LAMBDA-3](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/3) | Gerar e devolver o JWT do cliente | `serverless`, `security` | [LAMBDA-2](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/2), [ARQ-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/183) (app) |
| [LAMBDA-4](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4) | Terraform da function e rota no API Gateway | `terraform`, `serverless`, `api-gateway` | [LAMBDA-3](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/3), [INFRA-4](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/4) (infra-k8s), [RDS-2](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/2) (infra-db) |
| [LAMBDA-5](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/5) | Observabilidade da function | `observability`, `serverless` | [LAMBDA-4](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4), [OBS-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/172) (app) |
| [LAMBDA-6](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/6) | CI/CD da function | `ci`, `cd`, `serverless` | [LAMBDA-4](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4), [ORG-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/167) (app) |
| [LAMBDA-7](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/7) | README do repositório da Lambda | `docs`, `delivery` | [LAMBDA-5](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/5), [LAMBDA-6](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/6) |
| [LAMBDA-8](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/8) | (Opcional) Notificações serverless | `serverless` | [LAMBDA-4](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4) |
| [LAMBDA-9](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/9) | Feature flag de provedor na function (Terraform e runtime) | `terraform`, `serverless` | [LAMBDA-1](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/1), [INFRA-8](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/8) (infra-k8s) |

### Aplicação (repositório atual) — `thierryiago/SOAT-Lil-Golden-Hammer`


**Organização**

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [ORG-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/167) | Organizar os 4 repositórios, branches e proteções | `ci`, `security` | — |
| [ORG-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/168) | Retirar o Terraform da aplicação após a migração | `terraform`, `tech-debt` | [INFRA-1](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/1) (infra-k8s), [RDS-1](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/1) (infra-db), [PIPE-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/180) |
| [ORG-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/190) | Feature flag LocalStack/AWS Academy nos 4 repositórios (issue de acompanhamento) | `architecture`, `terraform`, `cd` | — |

**Autenticação por CPF na API**

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [AUTH-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/169) | Aceitar o JWT do cliente emitido pela Lambda | `api`, `security` | [ARQ-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/183) |
| [AUTH-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/170) | Proteger as rotas sensíveis com autenticação por CPF | `api`, `security` | [AUTH-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/169) |
| [AUTH-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/171) | Restringir a emissão do token administrativo | `api`, `security` | [AUTH-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/169) |

**Observabilidade**

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [OBS-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/172) | Logs estruturados em JSON com correlação entre requisições | `observability`, `api` | — |
| [OBS-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/173) | Instrumentar a API com OpenTelemetry enviando ao New Relic | `observability`, `api` | [OBS-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/172) |
| [OBS-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/174) | Métricas de negócio das ordens de serviço | `observability`, `domain` | [OBS-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/173) |
| [OBS-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/175) | Dashboards e alertas como código no New Relic | `observability`, `terraform` | [OBS-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/174), [OBS-5](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/176), [INFRA-5](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/5) (infra-k8s), [LAMBDA-5](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/5) (lambda) |
| [OBS-5](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/176) | Health checks e uptime | `observability`, `kubernetes` | [OBS-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/173), [INFRA-4](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/4) (infra-k8s) |

**Banco de dados**

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [DBM-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/177) | Revisar o modelo relacional, índices e constraints | `database`, `tech-debt` | — |
| [DBM-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/178) | Justificativa formal do banco e diagramas ER | `docs`, `database` | [DBM-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/177) |

**CI/CD da aplicação**

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [PIPE-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/179) | Overlay Kustomize de produção | `kubernetes` | [OBS-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/173) |
| [PIPE-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/180) | CD para produção na AWS Academy | `ci`, `cd`, `kubernetes` | [ORG-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/167), [PIPE-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/179), [INFRA-4](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/4) (infra-k8s), [RDS-2](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/2) (infra-db), [LAMBDA-4](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4) (lambda) |
| [PIPE-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/189) | Scripts de deploy e esteira com seleção de provedor | `kubernetes`, `cd` | [PIPE-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/179), [INFRA-10](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/10) (infra-k8s), [RDS-6](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/9) (infra-db) |

**Documentação da arquitetura**

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [ARQ-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/181) | Diagrama de componentes com a visão de nuvem | `docs`, `delivery` | [INFRA-4](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/4) (infra-k8s), [LAMBDA-4](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4) (lambda), [OBS-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/175) |
| [ARQ-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/182) | Diagramas de sequência: autenticação por CPF e abertura de OS | `docs`, `delivery` | [AUTH-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/170), [LAMBDA-3](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/3) (lambda) |
| [ARQ-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/183) | RFCs das decisões técnicas | `docs`, `architecture` | — |
| [ARQ-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/184) | ADRs das decisões arquiteturais permanentes | `docs`, `architecture` | [ARQ-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/183) |

**Entrega**

| ID | Título | Labels | Depende de |
|---|---|---|---|
| [ENT-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/185) | README da aplicação para a Fase 3 | `docs`, `delivery` | [ORG-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/168), [PIPE-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/180), [OBS-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/175), [AUTH-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/170) |
| [ENT-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/186) | Collection e Swagger com o fluxo de autenticação por CPF | `api`, `docs` | [AUTH-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/170), [AUTH-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/171), [LAMBDA-4](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4) (lambda) |
| [ENT-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/187) | Roteiro e gravação do vídeo (até 15 min) | `delivery` | [ENT-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/185), [ENT-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/186), [OBS-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/175), [PIPE-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/180), [LAMBDA-6](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/6) (lambda), [INFRA-6](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/6) (infra-k8s), [RDS-4](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/4) (infra-db) |
| [ENT-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/188) | PDF de entrega | `delivery` | [ENT-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/187), [ARQ-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/181), [ARQ-2](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/182), [ARQ-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/184), [INFRA-7](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/7) (infra-k8s), [RDS-5](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/5) (infra-db), [LAMBDA-7](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/7) (lambda) |

## 5. Ordem de execução (ondas)

```
Onda 0  ── ORG-1 (repos, branches, proteções) · ARQ-3 (RFCs) · INFRA-1 → INFRA-2 (flag + spike no Learner Lab)
Onda 1  ── Trilha código:  OBS-1 → OBS-2 → OBS-3 · AUTH-1 → AUTH-2, AUTH-3 · DBM-1 → DBM-2
        ── Trilha infra:   INFRA-3, INFRA-4 · RDS-1 → RDS-2, RDS-3
        ── Trilha Lambda:  LAMBDA-1 → LAMBDA-2 → LAMBDA-3
Onda 2  ── LAMBDA-4 → LAMBDA-5 · INFRA-5 · PIPE-1 · CI/CD: INFRA-6 → RDS-4, LAMBDA-6
Onda 3  ── PIPE-2 (CD de produção) → ORG-2 · OBS-5 → OBS-4 (dashboards e alertas) · ARQ-4 · LAMBDA-8 (opcional)
Onda 4  ── ARQ-1, ARQ-2, ENT-2, INFRA-7, RDS-5, LAMBDA-7 → ENT-1 → ENT-3 (vídeo) → ENT-4 (PDF)
```

**Caminho crítico:** INFRA-1/2 → INFRA-4 → RDS-1/2 → LAMBDA-4 → PIPE-2 → OBS-4 → vídeo. As frentes de código (AUTH, OBS, DBM) não dependem da AWS e podem começar já. AUTH-1 só precisa do contrato do token definido na RFC-003.

## 6. Riscos e pontos a validar cedo

- **Serviços do Learner Lab** (spike da INFRA-2): EKS e Lambda com `LabRole`, API Gateway HTTP, SSM Parameter Store e a extension do New Relic na Lambda. Se o SSM for bloqueado, o plano B é passar os segredos por variáveis sensíveis do Terraform vindas dos secrets do CI.
- **API Gateway → load balancer:** a integração precisa do hostname do NLB criado pelo Service do Kubernetes, que não existe no Terraform. O CD da aplicação atualiza a integração depois do rollout (PIPE-2). No LocalStack o `LoadBalancer` fica pendente no k3d, então a rota pelo gateway pode precisar apontar para a porta publicada do nó.
- **LocalStack:** API Gateway v2, EKS e RDS exigem o `LOCALSTACK_AUTH_TOKEN`, que já é usado. A Lambda no LocalStack roda em container e precisa do socket do Docker, como o EKS.
- **Proteção de branches:** os 4 repositórios são públicos, então a proteção funciona no plano Free. Com 1 aprovação obrigatória, ninguém faz merge sozinho, e o grupo precisa estar de acordo.
- **Dados pessoais:** CPF e e-mail aparecem nos logs, no New Relic e nos tokens. O mascaramento é critério de aceite da OBS-1, da LAMBDA-2 e da LAMBDA-5.
- **ADR 0003:** fica substituído pelo ADR da feature flag (ARQ-4). O LocalStack continua valendo para dev local e para a validação dos PRs.

## 7. Próximos passos

1. Revisar este plano com o grupo, principalmente a seção 2 (decisões propostas) e os nomes dos repositórios.
2. Rodar `draft/criar-backlog-fase3.ps1 -DryRun` e depois sem `-DryRun`. O script cria os 3 repositórios novos (públicos, com `develop`), as labels, as milestones e as 42 issues, e troca as dependências pelos números reais.
3. Rodar o spike do Learner Lab (INFRA-2) antes de investir no Terraform da Lambda e do gateway.
4. Definir a data de entrega e incluí-la nas 4 milestones.
