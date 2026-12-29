<#
.SYNOPSIS
  Cria no GitHub o backlog da Fase 3 do Tech Challenge nos 4 repositórios
  (repositórios novos, branch develop, labels, milestones e 42 issues), seguindo draft/plano-fase-3.md.

.DESCRIPTION
  Requisitos: Windows PowerShell 5.1 ou PowerShell 7+, e GitHub CLI (gh) autenticado
  (gh auth login) com permissão para criar repositórios na conta do -Owner.
  Usa só a API REST (gh api), com os corpos enviados como arquivos JSON UTF-8 sem BOM.
  É idempotente: pode rodar de novo sem duplicar repositórios, labels, milestones ou issues.

.PARAMETER ProtegerBranches
  Também protege main e develop nos 4 repositórios (PR obrigatório, sem push direto,
  vale também para admins). Desligado por padrão: combine com o grupo antes (ORG-1).

.EXAMPLE
  # Na raiz do repositório da aplicação:
  powershell -ExecutionPolicy Bypass -File .\draft\criar-backlog-fase3.ps1 -DryRun
  powershell -ExecutionPolicy Bypass -File .\draft\criar-backlog-fase3.ps1
  powershell -ExecutionPolicy Bypass -File .\draft\criar-backlog-fase3.ps1 -ProtegerBranches -Aprovacoes 1
#>
param(
    [switch]$ForcarRecriacao,
    [string]$Owner = 'thierryiago',
    [string]$Plano = (Join-Path 'draft' 'plano-fase-3.md'),
    [string]$Relatorio = (Join-Path 'draft' 'relatorio-issues-fase-3.md'),
    [switch]$DryRun,
    [switch]$ProtegerBranches,
    [int]$Aprovacoes = 1
)

$ErrorActionPreference = 'Stop'
if (-not $ForcarRecriacao) {
    throw ('O backlog da Fase 3 já foi criado. As issues receberam ajustes direto no GitHub (ambiente único em 11/11, feature flag LocalStack/AWS e as issues INFRA-8..10, RDS-6, LAMBDA-9, PIPE-3 e ORG-3 em 16/11) e o repositório da aplicação agora se chama SOAT-Lil-Golden-Hammer. ' +
           'Rodar este script de novo reescreveria os corpos e desfaria esses ajustes. Use -ForcarRecriacao só se for recriar tudo do zero.')
}
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

$MilestoneTitle = 'Fase 3 - Tech Challenge'
$MilestoneDesc = 'Operação corporativa: API Gateway, autenticação serverless por CPF, 4 repositórios com CI/CD, AWS Academy/LocalStack via feature flag, observabilidade com New Relic e modelagem do banco.'

# Repositórios: o atual (app) e os 3 novos. Ajuste os nomes aqui se o grupo preferir outros.
$Repos = @{
    'app' = @{ name = 'SOAT-Fase-1-Lil-Golden-Hammer'; create = $false; desc = 'Aplicação principal (API .NET) executando em Kubernetes' }
    'lambda' = @{ name = 'SOAT-Oficina-Lambda-Auth'; create = $true; desc = 'Tech Challenge SOAT Fase 3 - Function serverless de autenticação por CPF' }
    'infra-k8s' = @{ name = 'SOAT-Oficina-Infra-K8s'; create = $true; desc = 'Tech Challenge SOAT Fase 3 - Terraform da rede, do cluster EKS e do API Gateway' }
    'infra-db' = @{ name = 'SOAT-Oficina-Infra-DB'; create = $true; desc = 'Tech Challenge SOAT Fase 3 - Terraform do banco PostgreSQL gerenciado (RDS)' }
}
$RepoTitles = @{
    'app' = 'Aplicação (repositório atual)'
    'lambda' = 'Lambda de autenticação'
    'infra-k8s' = 'Infraestrutura Kubernetes'
    'infra-db' = 'Infraestrutura do banco'
}

$Labels = @{
    'fase-3' = @('5319E7', 'Escopo do Tech Challenge Fase 3')
    'api-gateway' = @('FF9900', 'API Gateway, roteamento e throttling')
    'serverless' = @('F9A03F', 'Functions serverless (Lambda)')
    'observability' = @('0052CC', 'Monitoramento, logs, métricas, traces e alertas')
    'database' = @('0E8A16', 'Banco de dados e modelagem relacional')
    'api' = @('006B75', 'Criação ou alteração de endpoints da API')
    'architecture' = @('1D76DB', 'Mudancas estruturais de arquitetura')
    'cd' = @('0366D6', 'Entrega contínua / deploy automatizado')
    'ci' = @('C5DEF5', 'Integracao continua / pipeline')
    'delivery' = @('E99695', 'Entregáveis do Tech Challenge (vídeo, PDF, README)')
    'docker' = @('2496ED', 'Dockerfile, docker-compose e imagens')
    'docs' = @('BFD4F2', 'Documentacao')
    'domain' = @('5319E7', 'Mudancas no modelo de dominio')
    'kubernetes' = @('326CE5', 'Manifestos e recursos Kubernetes (/k8s)')
    'security' = @('B60205', 'Seguranca / autorizacao')
    'tech-debt' = @('D93F0B', 'Debito tecnico a ser pago')
    'terraform' = @('7B42BC', 'Infraestrutura como código')
    'testing' = @('FBCA04', 'Testes automatizados')
}

# Issues (Repo = chave de $Repos; Deps = IDs do plano, de qualquer repositório)
$Issues = @(
    [ordered]@{
        Id = 'INFRA-1'; Repo = 'infra-k8s'; Title = 'Estruturar o repositório a partir do infra/ da Fase 2'
        Labels = @('terraform')
        Desc = 'Trazer para este repositório o Terraform de rede, IAM e EKS que hoje está em `infra/` da aplicação (`network.tf`, `iam.tf`, `eks.tf`, `providers.tf`, `versions.tf`, `variables.tf`, `bootstrap/`). O `rds.tf` vai para o repositório de banco. Expor como outputs tudo o que os outros repositórios vão consumir via `terraform_remote_state`: VPC, subnets públicas e privadas, security group do cluster, nome e endpoint do cluster.'
        Criteria = @(
            '`terraform fmt -check` e `terraform validate` passam.'
            'Backend S3 com key própria (`infra-k8s/terraform.tfstate`) e `use_lockfile = true`; bootstrap do bucket documentado.'
            'Outputs documentados como contrato para os repositórios de banco, da Lambda e da aplicação.'
            'README registra que Dockerfile não se aplica a este repositório.'
        )
        Deps = @('ORG-1')
    }
    [ordered]@{
        Id = 'INFRA-2'; Repo = 'infra-k8s'; Title = 'Feature flag de provedor: LocalStack ou AWS Academy'
        Labels = @('terraform', 'architecture')
        Desc = 'Criar a variável `cloud_provider` (`"localstack"` | `"aws"`, com `validation`) lida do `terraform.tfvars`. Com `localstack`, o provider usa os endpoints do LocalStack e as credenciais `test`; com `aws`, usa as credenciais do Learner Lab (variáveis de ambiente `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`, `AWS_SESSION_TOKEN`) e nenhum endpoint customizado. Provedor controlado pela variável `cloud_provider` (`localstack` | `aws`) do `terraform.tfvars`. Na AWS Academy não é possível criar IAM roles: usar o `LabRole` existente (`data "aws_iam_role" "lab" { name = "LabRole" }`). No LocalStack as roles são criadas pelo Terraform e as credenciais são `test`/`test`. Este repositório é a implementação de referência do padrão, replicada nos repositórios de banco e da Lambda.'
        Criteria = @(
            '`terraform plan` funciona com os dois valores da flag.'
            'Diferenças entre provedores concentradas em `locals`, `providers.tf` e `iam.tf` (sem condicionais espalhadas).'
            '`terraform.tfvars.example` com os dois cenários comentados.'
            'Spike no Learner Lab confirmando EKS com `LabRole`, API Gateway HTTP, Lambda com `LabRole` e SSM Parameter Store; resultado registrado na RFC de nuvem (ARQ-3).'
        )
        Deps = @('INFRA-1')
    }
    [ordered]@{
        Id = 'INFRA-3'; Repo = 'infra-k8s'; Title = 'Ambientes de homologação e produção da infraestrutura'
        Labels = @('terraform', 'cd')
        Desc = 'A infraestrutura é compartilhada: um cluster EKS hospeda hml e prod em namespaces (`oficina-hml` e `oficina-prod`, criados pelos overlays da aplicação). Neste repositório, a branch `develop` (homologação) aplica a infraestrutura no LocalStack, como validação sem custo, e a `main` (produção) aplica na AWS Academy. Criar `envs/hml.tfvars` (`cloud_provider = "localstack"`) e `envs/prod.tfvars` (`cloud_provider = "aws"`), com state separado por ambiente.'
        Criteria = @(
            'tfvars por ambiente e state separado por ambiente.'
            'README explica o que significa homologação neste repositório e nos demais (link para a RFC de repositórios e branches).'
            'Capacidade do node group compatível com hml + prod no mesmo cluster (requests/limits somados).'
        )
        Deps = @('INFRA-2')
    }
    [ordered]@{
        Id = 'INFRA-4'; Repo = 'infra-k8s'; Title = 'API Gateway HTTP na frente da aplicação'
        Labels = @('terraform', 'api-gateway', 'security')
        Desc = 'Criar `aws_apigatewayv2_api` (HTTP API) com os stages `hml` e `prod`, rota padrão `ANY /{proxy+}` com integração HTTP proxy para o load balancer da API de cada ambiente (URL recebida por variável e atualizada pelo CD da aplicação), throttling por stage e access log em JSON com `requestId`, repassando o header `X-Correlation-Id` ao backend. A rota de autenticação (`POST /auth/cpf`) é criada pelo repositório da Lambda, que lê o ID do gateway via remote state.'
        Criteria = @(
            'Outputs com o ID do gateway e a URL de invocação de cada stage.'
            'Throttling e access logs configurados nos dois stages.'
            '`curl <url-do-stage>/health/ready` responde passando pelo gateway na AWS Academy.'
            'No LocalStack, rota funcionando ou limitação documentada (o Service `LoadBalancer` fica pendente no k3d).'
        )
        Deps = @('INFRA-2')
    }
    [ordered]@{
        Id = 'INFRA-5'; Repo = 'infra-k8s'; Title = 'Integração do cluster com o New Relic'
        Labels = @('kubernetes', 'observability')
        Desc = 'Instalar o bundle Kubernetes do New Relic (`nri-bundle` via Helm, pelo provider `helm` do Terraform) para coletar CPU, memória, pods, eventos e logs do cluster, com a license key vinda de secret. Garantir o metrics-server (addon do EKS na AWS; no k3d do LocalStack ele já vem) para o HPA.'
        Criteria = @(
            'Cluster aparece no Kubernetes Explorer do New Relic, com CPU e memória por pod e por namespace.'
            'License key fora do Git (variável sensível alimentada pelo secret do CI).'
            '`kubectl top pods` funciona no cluster da AWS Academy.'
        )
        Deps = @('INFRA-3')
    }
    [ordered]@{
        Id = 'INFRA-6'; Repo = 'infra-k8s'; Title = 'CI/CD do repositório de infraestrutura Kubernetes'
        Labels = @('ci', 'cd', 'terraform')
        Desc = 'Workflows do GitHub Actions: em PR, `fmt -check`, `validate`, `tflint` e `plan` contra o LocalStack do runner, com o plan comentado no PR; push na `develop` aplica no LocalStack do runner e roda um smoke (`kubectl get nodes`); push na `main` aplica na AWS Academy no environment `prod`, com aprovação manual, começando por `aws sts get-caller-identity` para falhar com mensagem clara quando as credenciais do lab expiraram. Secrets: `LOCALSTACK_AUTH_TOKEN`, `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`, `AWS_SESSION_TOKEN` e `NEW_RELIC_LICENSE_KEY`.'
        Criteria = @(
            'Os três gatilhos (PR, `develop`, `main`) funcionam.'
            'Plan visível no PR.'
            'Procedimento de renovação das credenciais do Learner Lab documentado (`gh secret set ... --env prod`).'
            'A proteção da `main` e da `develop` exige o check do CI.'
        )
        Deps = @('INFRA-3', 'ORG-1')
    }
    [ordered]@{
        Id = 'INFRA-7'; Repo = 'infra-k8s'; Title = 'README do repositório de infraestrutura Kubernetes'
        Labels = @('docs', 'delivery')
        Desc = 'Documentar o propósito, as tecnologias, os pré-requisitos, o uso da flag `cloud_provider`, `apply` e `destroy` em cada provedor, os outputs consumidos pelos outros repositórios, custos e o alerta para destruir os recursos depois das demos.'
        Criteria = @(
            'Todas as seções exigidas pelo enunciado presentes.'
            'Diagrama Mermaid da arquitetura deste repositório (VPC, subnets, EKS, node group, API Gateway).'
            'Links para os outros três repositórios e para o Swagger/Postman.'
        )
        Deps = @('INFRA-4', 'INFRA-5', 'INFRA-6')
    }
    [ordered]@{
        Id = 'RDS-1'; Repo = 'infra-db'; Title = 'Estruturar o repositório com o Terraform do RDS'
        Labels = @('terraform', 'database')
        Desc = 'Trazer o `rds.tf` da Fase 2: PostgreSQL 16 `db.t3.micro`, subnet group nas subnets privadas, security group liberando a porta 5432 apenas para o security group do cluster e o da Lambda, senha gerada com `random_password`. A rede é lida por `terraform_remote_state` do repositório de infraestrutura Kubernetes. Provedor controlado pela variável `cloud_provider` (`localstack` | `aws`) do `terraform.tfvars`. Na AWS Academy não é possível criar IAM roles: usar o `LabRole` existente (`data "aws_iam_role" "lab" { name = "LabRole" }`). No LocalStack as roles são criadas pelo Terraform e as credenciais são `test`/`test`.'
        Criteria = @(
            '`fmt -check`, `validate` e `plan` nos dois provedores.'
            'Nenhuma senha no Git; outputs sensíveis (endpoint, porta, usuário, senha).'
            '`skip_final_snapshot = true` e `deletion_protection = false` para permitir o destroy no Academy.'
        )
        Deps = @('INFRA-1', 'INFRA-2')
    }
    [ordered]@{
        Id = 'RDS-2'; Repo = 'infra-db'; Title = 'Bancos por ambiente e entrega das credenciais'
        Labels = @('database', 'security')
        Desc = 'Uma instância e dois bancos (`oficina_hml` e `oficina_prod`); o Job de migrations da aplicação cria o banco se ele não existir. Publicar a connection string de cada ambiente em parâmetro `SecureString` do SSM Parameter Store (`/oficina/<env>/db/connection-string`), consumido pela Lambda e pelo CD da aplicação. Avaliar um usuário somente leitura para a Lambda.'
        Criteria = @(
            'Parâmetros criados nos dois provedores (se o SSM for bloqueado no Academy, alternativa documentada).'
            'Lambda e aplicação leem a connection string sem a senha passar por variáveis de CI.'
            'Usuário de leitura criado ou decisão documentada.'
        )
        Deps = @('RDS-1')
    }
    [ordered]@{
        Id = 'RDS-3'; Repo = 'infra-db'; Title = 'Parâmetros, backup e performance do PostgreSQL'
        Labels = @('database', 'terraform')
        Desc = '`aws_db_parameter_group` com `log_min_duration_statement` (queries lentas), `pg_stat_statements` e timezone UTC; janela de backup e retenção compatíveis com o Academy; criptografia em repouso; Performance Insights se disponível.'
        Criteria = @(
            'Parameter group aplicado à instância.'
            'Queries lentas aparecem no log do RDS.'
            'Decisões registradas no README.'
        )
        Deps = @('RDS-1')
    }
    [ordered]@{
        Id = 'RDS-4'; Repo = 'infra-db'; Title = 'CI/CD do repositório de banco'
        Labels = @('ci', 'cd', 'terraform')
        Desc = 'Mesmo fluxo da infraestrutura Kubernetes: em PR, `fmt`, `validate`, `tflint` e `plan` comentado; push na `develop` aplica no LocalStack do runner (subindo também a rede do repositório de infraestrutura Kubernetes); push na `main` aplica na AWS Academy no environment `prod`, com aprovação e checagem de credenciais.'
        Criteria = @(
            'Os três gatilhos funcionam.'
            'Plan visível no PR.'
            'A proteção das branches exige o check do CI.'
        )
        Deps = @('RDS-1', 'INFRA-6')
    }
    [ordered]@{
        Id = 'RDS-5'; Repo = 'infra-db'; Title = 'README do repositório de banco'
        Labels = @('docs', 'delivery', 'database')
        Desc = 'Propósito, tecnologias, execução e deploy, diagrama da arquitetura deste repositório (RDS nas subnets privadas, acesso a partir do EKS e da Lambda, parâmetros no SSM) e link para a justificativa formal do banco e o modelo ER (DBM-2, no repositório da aplicação).'
        Criteria = @(
            'Todas as seções exigidas pelo enunciado presentes.'
            'Diagrama Mermaid.'
            'Links para os outros três repositórios.'
        )
        Deps = @('RDS-2', 'RDS-4', 'DBM-2')
    }
    [ordered]@{
        Id = 'LAMBDA-1'; Repo = 'lambda'; Title = 'Estrutura do projeto da function de autenticação'
        Labels = @('serverless')
        Desc = 'Projeto .NET (mesmo ecossistema da API) com Lambda Annotations ou `Amazon.Lambda.APIGatewayEvents`, no runtime gerenciado mais recente suportado pelo Lambda e pelo LocalStack (`dotnet8`, ou `dotnet10` se já disponível), empacotado como zip. Projeto de testes e Dockerfile para rodar localmente com o Runtime Interface Emulator.'
        Criteria = @(
            '`dotnet test` verde.'
            'Pacote zip gerado por script reproduzível.'
            'Execução local documentada.'
        )
        Deps = @('ORG-1')
    }
    [ordered]@{
        Id = 'LAMBDA-2'; Repo = 'lambda'; Title = 'Validar o CPF e consultar o cliente na base'
        Labels = @('serverless', 'database', 'security')
        Desc = 'Receber `POST /auth/cpf` com `{ "cpf": "..." }`; normalizar e validar os dígitos verificadores (mesma regra do `Customer` da API, com casos de teste equivalentes); consultar `Customers` por `Document` com Npgsql e query parametrizada, verificando `IsActive`. Respostas: 400 para CPF inválido, 401 genérico para cliente inexistente (sem revelar se o CPF existe) e 403 para cliente inativo.'
        Criteria = @(
            'CPF com e sem máscara aceitos.'
            'Nenhum CPF completo em log (sempre mascarado).'
            'Conexão reaproveitada entre invocações e timeout curto.'
            'Testes unitários e de integração com PostgreSQL (Testcontainers).'
        )
        Deps = @('LAMBDA-1')
    }
    [ordered]@{
        Id = 'LAMBDA-3'; Repo = 'lambda'; Title = 'Gerar e devolver o JWT do cliente'
        Labels = @('serverless', 'security')
        Desc = 'Emitir JWT HS256 com `iss` e `aud` iguais aos da API, `sub` = id do cliente, `role` = `customer`, `jti` e expiração curta (ex.: 30 min). Resposta `{ accessToken, tokenType, expiresAt }`, o mesmo contrato do `AccessTokenResponse` da API. Chave lida do SSM (`/oficina/<env>/jwt/signing-key`), compartilhada com a API, conforme a RFC de autenticação.'
        Criteria = @(
            'Token aceito pela API (teste de contrato cruzado com a AUTH-1).'
            'Chave nunca em log nem no Git.'
            'Testes de claims e expiração.'
        )
        Deps = @('LAMBDA-2', 'ARQ-3')
    }
    [ordered]@{
        Id = 'LAMBDA-4'; Repo = 'lambda'; Title = 'Terraform da function e rota no API Gateway'
        Labels = @('terraform', 'serverless', 'api-gateway')
        Desc = '`aws_lambda_function` em VPC (subnets privadas, security group liberado no RDS), com aliases `hml` e `prod` e variáveis por ambiente; integração `AWS_PROXY` e rota `POST /auth/cpf` em cada stage do API Gateway (ID lido do remote state da infraestrutura Kubernetes) e `aws_lambda_permission`. Provedor controlado pela variável `cloud_provider` (`localstack` | `aws`) do `terraform.tfvars`. Na AWS Academy não é possível criar IAM roles: usar o `LabRole` existente (`data "aws_iam_role" "lab" { name = "LabRole" }`). No LocalStack as roles são criadas pelo Terraform e as credenciais são `test`/`test`.'
        Criteria = @(
            '`curl -X POST <url-do-stage>/auth/cpf` devolve token nos dois provedores.'
            'Nova versão publicada sem downtime (publish + atualização do alias).'
            'Logs da function no CloudWatch.'
        )
        Deps = @('LAMBDA-3', 'INFRA-4', 'RDS-2')
    }
    [ordered]@{
        Id = 'LAMBDA-5'; Repo = 'lambda'; Title = 'Observabilidade da function'
        Labels = @('observability', 'serverless')
        Desc = 'Logs JSON usando o `requestId` do API Gateway e o `X-Correlation-Id` como correlação, no mesmo formato da API (OBS-1); New Relic Lambda extension (layer) enviando invocações, duração, erros e logs com a license key, sem IAM role extra; métrica de falhas de autenticação por motivo (CPF inválido, inexistente, inativo, erro de banco).'
        Criteria = @(
            'Invocações, duração e erros visíveis no New Relic.'
            'Logs correlacionados com a requisição do gateway e da API.'
            'CPF mascarado em todos os logs.'
        )
        Deps = @('LAMBDA-4', 'OBS-1')
    }
    [ordered]@{
        Id = 'LAMBDA-6'; Repo = 'lambda'; Title = 'CI/CD da function'
        Labels = @('ci', 'cd', 'serverless')
        Desc = 'Em PR: build, testes e `terraform plan` contra o LocalStack. Push na `develop`: deploy no alias e stage `hml` na AWS Academy. Push na `main`: deploy no `prod`, com aprovação. Checagem de credenciais do Learner Lab antes do deploy e smoke test chamando `/auth/cpf` do ambiente depois.'
        Criteria = @(
            'Os três gatilhos funcionam.'
            'Smoke test pós-deploy verde.'
            'A proteção das branches exige o check do CI.'
        )
        Deps = @('LAMBDA-4', 'ORG-1')
    }
    [ordered]@{
        Id = 'LAMBDA-7'; Repo = 'lambda'; Title = 'README do repositório da Lambda'
        Labels = @('docs', 'delivery')
        Desc = 'Propósito, tecnologias, contrato de `POST /auth/cpf` (request, respostas e códigos), execução local, deploy, diagrama da arquitetura deste repositório (API Gateway → Lambda → RDS/SSM → New Relic) e link para o Swagger/Postman.'
        Criteria = @(
            'Todas as seções exigidas pelo enunciado presentes.'
            'Diagrama Mermaid.'
            'Links para os outros três repositórios.'
        )
        Deps = @('LAMBDA-5', 'LAMBDA-6')
    }
    [ordered]@{
        Id = 'LAMBDA-8'; Repo = 'lambda'; Title = '(Opcional) Notificações serverless'
        Labels = @('serverless')
        Desc = 'O desafio cita soluções serverless também para notificações. Opcional: a API publica os eventos de mudança de status numa fila SQS e uma segunda function envia o e-mail (Mailpit no LocalStack; SES em sandbox na AWS Academy).'
        Criteria = @(
            'Decisão de fazer ou não registrada na RFC de arquitetura.'
            'Se feito: e-mails de status continuam chegando, com retry e DLQ.'
        )
        Deps = @('LAMBDA-4')
    }
    [ordered]@{
        Id = 'ORG-1'; Repo = 'app'; Title = 'Organizar os 4 repositórios, branches e proteções'
        Labels = @('ci', 'security')
        Desc = 'Repositórios: aplicação (este), `SOAT-Oficina-Lambda-Auth`, `SOAT-Oficina-Infra-K8s` e `SOAT-Oficina-Infra-DB`. Em todos: branches `develop` (homologação) e `main` (produção) protegidas, sem push direto, PR obrigatório com CI verde e ao menos 1 aprovação; GitHub Environments `hml` e `prod` (prod com aprovação manual); usuário `soat-architecture` como colaborador.'
        Criteria = @(
            'Proteção ativa nos 4 repositórios e testada (push direto recusado).'
            'Environments `hml` e `prod` criados com os secrets de cada um.'
            '`soat-architecture` convidado nos 4 repositórios.'
        )
        Deps = @()
    }
    [ordered]@{
        Id = 'ORG-2'; Repo = 'app'; Title = 'Retirar o Terraform da aplicação após a migração'
        Labels = @('terraform', 'tech-debt')
        Desc = 'Remover `infra/` deste repositório quando a INFRA-1 e a RDS-1 estiverem aplicando nos novos repositórios. O CD passa a ler os outputs da infraestrutura (remote state ou SSM). Atualizar o README e marcar o ADR 0003 como substituído pelo ADR da feature flag.'
        Criteria = @(
            '`infra/` removido e nenhuma referência quebrada no README ou nos workflows.'
            'ADR 0003 com status `Substituído`.'
        )
        Deps = @('INFRA-1', 'RDS-1', 'PIPE-2')
    }
    [ordered]@{
        Id = 'AUTH-1'; Repo = 'app'; Title = 'Aceitar o JWT do cliente emitido pela Lambda'
        Labels = @('api', 'security')
        Desc = 'Validar o token do cliente (mesmos `iss`, `aud` e chave da LAMBDA-3, chave lida de secret) e criar as políticas `Customer` (claim `role=customer`) e `Admin`. Ownership: o cliente só acessa recursos cujo `CustomerId` seja igual ao `sub` do token.'
        Criteria = @(
            'Políticas registradas e aplicadas por atributo nos controllers.'
            'Testes de contrato com token de cliente, de admin, expirado e de outro cliente (403).'
        )
        Deps = @('ARQ-3')
    }
    [ordered]@{
        Id = 'AUTH-2'; Repo = 'app'; Title = 'Proteger as rotas sensíveis com autenticação por CPF'
        Labels = @('api', 'security')
        Desc = 'Hoje são anônimos: `GET /service-orders/{id}/track`, `GET /service-orders/track?document=` (expõe as OS de qualquer CPF) e `GET /notifications/approveBudget` e `rejectBudget`. Passar a exigir o token do cliente para consultar as próprias OS e o status e para aprovar ou recusar orçamento. Definir a matriz rota × perfil (anônimo, cliente, admin) e documentá-la no README e no Swagger (security scheme).'
        Criteria = @(
            'Matriz rota × perfil documentada.'
            'Nenhuma rota com dado de cliente anônima, exceto health checks e o webhook com token.'
            'Links dos e-mails levam a um fluxo que exige o token do cliente.'
            'Testes de contrato atualizados.'
        )
        Deps = @('AUTH-1')
    }
    [ordered]@{
        Id = 'AUTH-3'; Repo = 'app'; Title = 'Restringir a emissão do token administrativo'
        Labels = @('api', 'security')
        Desc = '`POST /api/v1/auth/token` é anônimo e emite token de admin para qualquer um. Exigir credencial de cliente técnico (`clientId` e `clientSecret` em secret) e emitir o token com `role=admin`.'
        Criteria = @(
            'Sem credencial válida → 401.'
            'Secret fora do Git (Secret do Kubernetes e secret do CI).'
            'Collection e `oficina.http` atualizados.'
        )
        Deps = @('AUTH-1')
    }
    [ordered]@{
        Id = 'OBS-1'; Repo = 'app'; Title = 'Logs estruturados em JSON com correlação entre requisições'
        Labels = @('observability', 'api')
        Desc = 'Saída de log em JSON (Serilog com formatter compacto ou `AddJsonConsole`) com timestamp, nível, mensagem, `traceId`, `spanId`, `correlationId`, rota, status e duração. Middleware lê o `X-Correlation-Id` (ou o `requestId` do API Gateway), gera um quando ausente, devolve na resposta e propaga para as chamadas de saída (SMTP, webhook). CPF e e-mail mascarados. Este formato é o padrão também para a Lambda.'
        Criteria = @(
            'Uma requisição é seguida nos logs do gateway, da Lambda e da API pelo mesmo id.'
            'Nenhum dado pessoal em claro nos logs.'
            'Testes do middleware de correlação.'
        )
        Deps = @()
    }
    [ordered]@{
        Id = 'OBS-2'; Repo = 'app'; Title = 'Instrumentar a API com OpenTelemetry enviando ao New Relic'
        Labels = @('observability', 'api')
        Desc = 'OpenTelemetry .NET para traces (ASP.NET Core, HttpClient, Npgsql/EF Core), métricas (runtime e latência por rota) e logs, exportando via OTLP para o New Relic (`otlp.nr-data.net`, header `api-key` vindo de secret). Atributos `service.name`, `deployment.environment` (hml/prod) e `service.version` (SHA da imagem).'
        Criteria = @(
            'Latência p50/p95 por endpoint visível no New Relic.'
            'Traces com spans do banco.'
            'hml e prod separados pelo atributo de ambiente.'
            'Exportação desligável por configuração no ambiente local.'
        )
        Deps = @('OBS-1')
    }
    [ordered]@{
        Id = 'OBS-3'; Repo = 'app'; Title = 'Métricas de negócio das ordens de serviço'
        Labels = @('observability', 'domain')
        Desc = 'Com `System.Diagnostics.Metrics`, exportado pelo OpenTelemetry: contador de OS criadas (volume diário), histograma de tempo por status (Diagnóstico, Execução, Finalização) calculado nas transições (Domain Events), contador de falhas no processamento de OS (exceções nos Use Cases, transições recusadas) e contador de falhas nas integrações (SMTP, webhook, banco), com tag do motivo.'
        Criteria = @(
            'Métricas visíveis no New Relic com as dimensões.'
            'Testes unitários das medições.'
            'Nomes e unidades documentados.'
        )
        Deps = @('OBS-2')
    }
    [ordered]@{
        Id = 'OBS-4'; Repo = 'app'; Title = 'Dashboards e alertas como código no New Relic'
        Labels = @('observability', 'terraform')
        Desc = 'Terraform com o provider `newrelic` (pasta `observability/` deste repositório) criando o dashboard com volume diário de OS, tempo médio por status, erros nas integrações, latência das APIs, CPU e memória do cluster, health checks e uptime, e invocações e erros da Lambda. Criar também as alert policies: falha no processamento de OS, taxa de erro e p95 acima do limite, pod reiniciando, health check falhando e erro na Lambda, com notificação por e-mail.'
        Criteria = @(
            '`terraform apply` cria o dashboard e os alertas.'
            'Consultas NRQL versionadas.'
            'Um alerta disparado de propósito e registrado para o vídeo.'
        )
        Deps = @('OBS-3', 'OBS-5', 'INFRA-5', 'LAMBDA-5')
    }
    [ordered]@{
        Id = 'OBS-5'; Repo = 'app'; Title = 'Health checks e uptime'
        Labels = @('observability', 'kubernetes')
        Desc = 'Monitor sintético do New Relic (ping) em `/health/ready` pelo API Gateway, em hml e prod. No LocalStack, sem URL pública, o uptime vem dos eventos das probes do Kubernetes. Expor versão e tempo no ar no `/health`.'
        Criteria = @(
            'Uptime em % disponível para o dashboard.'
            'Alerta quando o monitor falha.'
        )
        Deps = @('OBS-2', 'INFRA-4')
    }
    [ordered]@{
        Id = 'DBM-1'; Repo = 'app'; Title = 'Revisar o modelo relacional, índices e constraints'
        Labels = @('database', 'tech-debt')
        Desc = 'Hoje o `AppDbContext` declara um único índice (`ServiceOrderId`). Revisar e criar uma migration com: índice único em `Customers.Document` (consulta da Lambda), unicidade da placa do veículo, índice `(Status, CreateDate)` em `ServiceOrders` para a listagem priorizada, índice `(ServiceOrderId, data)` no histórico para as métricas, FKs com `ON DELETE` coerente, tamanhos de coluna e `CHECK` de status e quantidades.'
        Criteria = @(
            'Migration nova aplicada pelo bundle.'
            '`EXPLAIN ANALYZE` antes e depois das consultas principais registrado no PR.'
            'Testes de integração verdes.'
        )
        Deps = @()
    }
    [ordered]@{
        Id = 'DBM-2'; Repo = 'app'; Title = 'Justificativa formal do banco e diagramas ER'
        Labels = @('docs', 'database')
        Desc = 'Documento `docs/banco-de-dados.md`: por que PostgreSQL gerenciado (RDS), com ACID nas transições de OS e no estoque, modelo relacional, suporte do EF Core e custo no Academy; alternativas avaliadas (MySQL, SQL Server, DynamoDB); diagrama ER em Mermaid com todas as entidades e cardinalidades e a explicação de cada relacionamento; ajustes feitos na Fase 3 (DBM-1) e o porquê de cada um.'
        Criteria = @(
            'Diagrama ER reflete o modelo depois da migration da DBM-1.'
            'Linkado no README deste repositório e no do repositório de banco.'
            'Referenciado pela RFC de banco.'
        )
        Deps = @('DBM-1')
    }
    [ordered]@{
        Id = 'PIPE-1'; Repo = 'app'; Title = 'Overlays Kustomize por ambiente'
        Labels = @('kubernetes')
        Desc = 'Criar `k8s/overlays/aws-hml` e `k8s/overlays/aws-prod` (namespace, réplicas e limites do HPA, `deployment.environment`, URL pública do gateway, Service `LoadBalancer`/NLB), mantendo o overlay `localstack`. Configuração do OpenTelemetry e do New Relic via ConfigMap e Secret.'
        Criteria = @(
            '`kubectl kustomize` renderiza os três overlays.'
            'Diferenças entre ambientes só em patches.'
        )
        Deps = @('OBS-2')
    }
    [ordered]@{
        Id = 'PIPE-2'; Repo = 'app'; Title = 'CD para hml e prod na AWS Academy'
        Labels = @('ci', 'cd', 'kubernetes')
        Desc = 'Push na `develop` implanta no namespace `oficina-hml`; push na `main` implanta no `oficina-prod` (environment com aprovação). Passos: checagem das credenciais → kubeconfig do EKS → Secrets a partir do SSM (RDS-2) → Job de migrations → `kubectl apply -k k8s/overlays/aws-<env>` → rollout → atualização da integração do API Gateway com o hostname do load balancer → smoke test pelo gateway com token da Lambda. Os PRs continuam com o teste de ponta a ponta no LocalStack, fazendo checkout dos repositórios de infraestrutura na `main`.'
        Criteria = @(
            'Merge na `develop` ou na `main` implanta sem passo manual (além de credenciais válidas).'
            'Qualquer falha interrompe o pipeline.'
            'E2E do PR verde no LocalStack.'
        )
        Deps = @('ORG-1', 'PIPE-1', 'INFRA-4', 'RDS-2', 'LAMBDA-4')
    }
    [ordered]@{
        Id = 'ARQ-1'; Repo = 'app'; Title = 'Diagrama de componentes com a visão de nuvem'
        Labels = @('docs', 'delivery')
        Desc = 'Diagrama com API Gateway, Lambda, EKS (API, HPA, Mailpit), RDS, SSM, New Relic, GitHub Actions e os 4 repositórios, mostrando o que vale em cada provedor (AWS Academy e LocalStack).'
        Criteria = @(
            'Mermaid no README e exportação em imagem em `docs/diagramas/`.'
        )
        Deps = @('INFRA-4', 'LAMBDA-4', 'OBS-4')
    }
    [ordered]@{
        Id = 'ARQ-2'; Repo = 'app'; Title = 'Diagramas de sequência: autenticação por CPF e abertura de OS'
        Labels = @('docs', 'delivery')
        Desc = 'Fluxo de autenticação (cliente → API Gateway → Lambda → RDS → JWT) e fluxo de abertura de OS (admin ou cliente → gateway → API → banco → evento → e-mail), incluindo os caminhos de erro principais.'
        Criteria = @(
            'Mermaid no README e exportação em imagem em `docs/diagramas/`.'
        )
        Deps = @('AUTH-2', 'LAMBDA-3')
    }
    [ordered]@{
        Id = 'ARQ-3'; Repo = 'app'; Title = 'RFCs das decisões técnicas'
        Labels = @('docs', 'architecture')
        Desc = 'Criar `docs/rfc/` com template (contexto, proposta, alternativas, prós e contras, decisão, status) e as RFCs: RFC-001 nuvem (AWS Academy com feature flag para o LocalStack), RFC-002 banco de dados, RFC-003 estratégia de autenticação (Lambda + JWT HS256 validado na API × authorizer no gateway × Cognito), RFC-004 observabilidade (New Relic + OpenTelemetry) e RFC-005 organização dos repositórios e fluxo de branches (`develop` → hml, `main` → prod).'
        Criteria = @(
            'As cinco RFCs com status (Proposta/Aceita).'
            'RFC-001 inclui o resultado do spike no Learner Lab (INFRA-2).'
            'Decisões aceitas viram ADR quando forem permanentes (ARQ-4).'
        )
        Deps = @()
    }
    [ordered]@{
        Id = 'ARQ-4'; Repo = 'app'; Title = 'ADRs das decisões arquiteturais permanentes'
        Labels = @('docs', 'architecture')
        Desc = 'Novos ADRs em `docs/adr/`: 0004 comunicação síncrona REST via API Gateway; 0005 HPA (formalizando a decisão da Fase 2); 0006 feature flag `cloud_provider` (substitui o 0003); 0007 logs JSON com correlation id; 0008 separação em 4 repositórios com remote state.'
        Criteria = @(
            'Cinco ADRs no formato dos existentes.'
            'Índice em `docs/adr/README.md` atualizado.'
        )
        Deps = @('ARQ-3')
    }
    [ordered]@{
        Id = 'ENT-1'; Repo = 'app'; Title = 'README da aplicação para a Fase 3'
        Labels = @('docs', 'delivery')
        Desc = 'Atualizar o README: propósito, tecnologias, execução e deploy (local, LocalStack e AWS Academy), diagrama da arquitetura deste repositório, autenticação por CPF, observabilidade e links para os outros 3 repositórios, os deploys ativos e o Swagger/Postman.'
        Criteria = @(
            'Todas as seções exigidas pelo enunciado presentes.'
            'Nenhuma referência ao `infra/` removido.'
        )
        Deps = @('ORG-2', 'PIPE-2', 'OBS-4', 'AUTH-2')
    }
    [ordered]@{
        Id = 'ENT-2'; Repo = 'app'; Title = 'Collection e Swagger com o fluxo de autenticação por CPF'
        Labels = @('api', 'docs')
        Desc = 'Atualizar a collection Postman e o `oficina.http` com o fluxo pelo API Gateway: obter o token por CPF, usar as rotas de cliente, obter o token admin com credencial e usar as rotas administrativas. Variáveis `gatewayUrl`, `cpf`, `customerToken` e `adminToken`.'
        Criteria = @(
            'Collection exportada em `docs/` e coerente com o `oficina.http`.'
            'Swagger com os dois security schemes.'
        )
        Deps = @('AUTH-2', 'AUTH-3', 'LAMBDA-4')
    }
    [ordered]@{
        Id = 'ENT-3'; Repo = 'app'; Title = 'Roteiro e gravação do vídeo (até 15 min)'
        Labels = @('delivery')
        Desc = 'Roteiro cobrindo autenticação com CPF, execução da pipeline de CI/CD, deploy automatizado, consumo das APIs protegidas, dashboard de monitoramento com análise ao vivo e logs e traces em execução. Reservar uma sessão exclusiva do Learner Lab (credenciais expiram em ~4h): `apply` → CD → demo → `destroy`.'
        Criteria = @(
            'Vídeo de até 15 minutos no YouTube ou Vimeo (público ou não listado).'
            'Link nos READMEs.'
        )
        Deps = @('ENT-1', 'ENT-2', 'OBS-4', 'PIPE-2', 'LAMBDA-6', 'INFRA-6', 'RDS-4')
    }
    [ordered]@{
        Id = 'ENT-4'; Repo = 'app'; Title = 'PDF de entrega'
        Labels = @('delivery')
        Desc = 'Documento PDF único para o Portal do Aluno.'
        Criteria = @(
            'Links dos 4 repositórios, do vídeo e das documentações.'
            'Confirmação do `soat-architecture` em todos os repositórios.'
            'Checklist final do enunciado conferido.'
        )
        Deps = @('ENT-3', 'ARQ-1', 'ARQ-2', 'ARQ-4', 'INFRA-7', 'RDS-5', 'LAMBDA-7')
    }
)

# ---------------------------------------------------------------------------
# GitHub (REST via gh api)
# ---------------------------------------------------------------------------
$script:FakeNumber = 900

function Invoke-Gh {
    param([string]$Method, [string]$Path, $Payload = $null, [switch]$Write)

    if ($Write -and $DryRun) {
        Write-Host "  [dry-run] $Method $Path"
        $script:FakeNumber++
        return [pscustomobject]@{ number = $script:FakeNumber; html_url = "(dry-run #$($script:FakeNumber))" }
    }

    $ghArgs = @('api', '-X', $Method, $Path, '-H', 'Accept: application/vnd.github+json')
    $tmp = $null
    if ($null -ne $Payload) {
        $tmp = [System.IO.Path]::GetTempFileName()
        $json = $Payload | ConvertTo-Json -Depth 10 -Compress
        [System.IO.File]::WriteAllText($tmp, $json, $Utf8NoBom)
        $ghArgs += @('--input', $tmp)
    }

    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'   # stderr de comando nativo não deve abortar no PS 5.1
    try {
        $raw = & gh @ghArgs 2>&1
        $code = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $prev
        if ($tmp) { Remove-Item $tmp -ErrorAction SilentlyContinue }
    }

    $stdout = ($raw | Where-Object { $_ -is [string] }) -join "`n"
    if ($code -ne 0) {
        $stderr = ($raw | Where-Object { $_ -isnot [string] } | ForEach-Object { $_.ToString() }) -join "`n"
        throw "$Method $Path falhou: $stderr $stdout"
    }
    if ($Write) { Start-Sleep -Seconds 1 }   # evita o rate limit secundário de criação
    if ([string]::IsNullOrWhiteSpace($stdout)) { return $null }
    return ($stdout | ConvertFrom-Json)
}

# GET que devolve $null em 404 em vez de falhar
function Get-OrNull {
    param([string]$Path)
    try { return (Invoke-Gh -Method GET -Path $Path) }
    catch {
        if ($_.Exception.Message -match '404|Not Found|Branch not found') { return $null }
        throw
    }
}

function Get-All {
    param([string]$Path)
    $items = New-Object System.Collections.ArrayList
    $sep = if ($Path.Contains('?')) { '&' } else { '?' }
    $page = 1
    while ($true) {
        $batch = Invoke-Gh -Method GET -Path "$Path${sep}per_page=100&page=$page"
        $count = 0
        foreach ($x in $batch) { [void]$items.Add($x); $count++ }
        if ($count -lt 100) { break }
        $page++
    }
    return ,$items
}

function Repo-Path($key) { return "repos/$Owner/$($Repos[$key].name)" }

function Get-Body {
    param($Issue, [hashtable]$Numbers = $null)
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('## Descrição'); $lines.Add($Issue.Desc); $lines.Add(''); $lines.Add('## Critérios de aceite')
    foreach ($c in $Issue.Criteria) { $lines.Add("- [ ] $c") }
    $lines.Add(''); $lines.Add('## Dependências')
    if (@($Issue.Deps).Count -eq 0) { $lines.Add('Nenhuma') }
    foreach ($d in $Issue.Deps) {
        if ($d.StartsWith('#')) { $lines.Add("- $d"); continue }
        $target = $IssueById[$d]
        if ($Numbers -and $Numbers.ContainsKey($d)) {
            if ($target.Repo -eq $Issue.Repo) { $lines.Add("- #$($Numbers[$d]) ($d)") }
            else { $lines.Add("- $Owner/$($Repos[$target.Repo].name)#$($Numbers[$d]) ($d)") }
        } else {
            if ($target -and $target.Repo -ne $Issue.Repo) { $lines.Add("- $d ($($Repos[$target.Repo].name))") }
            else { $lines.Add("- $d") }
        }
    }
    $lines.Add(''); $lines.Add("_Repositório: $($RepoTitles[$Issue.Repo]). Plano: ``draft/plano-fase-3.md`` no repositório da aplicação._")
    return (($lines -join "`n") + "`n")
}

function Has-Prop($obj, $name) { return ($null -ne $obj) -and ($obj.PSObject.Properties.Name -contains $name) }

$IssueById = @{}
foreach ($iss in $Issues) { $IssueById[$iss.Id] = $iss }
$RepoOrder = @('app', 'infra-k8s', 'infra-db', 'lambda')
$notes = New-Object System.Collections.Generic.List[string]
$suffix = if ($DryRun) { '  (DRY-RUN)' } else { '' }
Write-Host "Owner: $Owner$suffix"

# --- Etapa 1: repositórios e branch develop
Write-Host "`n== Etapa 1 — repositórios e branch develop"
$ownerInfo = Invoke-Gh -Method GET -Path "users/$Owner"
$repoExists = @{}
foreach ($key in $RepoOrder) {
    $r = $Repos[$key]
    $info = Get-OrNull (Repo-Path $key)
    if ($info) {
        if (-not $info.permissions.push) { throw "Sem permissão de escrita em $Owner/$($r.name)." }
        Write-Host "  já existe: $Owner/$($r.name)"
        if ($r.create) { $notes.Add("Repositório ``$Owner/$($r.name)`` já existia (reutilizado).") }
        $repoExists[$key] = $true
    } elseif (-not $r.create) {
        throw "Repositório $Owner/$($r.name) não encontrado."
    } else {
        $payload = @{ name = $r.name; description = $r.desc; private = $false; auto_init = $true; has_issues = $true }
        $path = if ($ownerInfo.type -eq 'Organization') { "orgs/$Owner/repos" } else { 'user/repos' }
        [void](Invoke-Gh -Method POST -Path $path -Payload $payload -Write)
        Write-Host "  criado: $Owner/$($r.name) (público, com README)"
        $repoExists[$key] = -not $DryRun
    }

    if (-not $repoExists[$key]) { Write-Host "  [dry-run] criaria a branch develop em $($r.name)"; continue }
    $base = Repo-Path $key
    if (Get-OrNull "$base/branches/develop") {
        Write-Host "    develop já existe"
    } else {
        $repoInfo = Invoke-Gh -Method GET -Path $base
        $ref = Invoke-Gh -Method GET -Path "$base/git/ref/heads/$($repoInfo.default_branch)"
        [void](Invoke-Gh -Method POST -Path "$base/git/refs" -Payload @{ ref = 'refs/heads/develop'; sha = $ref.object.sha } -Write)
        Write-Host "    develop criada a partir de $($repoInfo.default_branch)"
    }
}

# --- Etapas 2 e 3: labels e milestone por repositório
$msNumber = @{}
foreach ($key in $RepoOrder) {
    $r = $Repos[$key]
    Write-Host "`n== Labels e milestone — $($r.name)"
    $needed = New-Object System.Collections.Generic.List[string]
    $needed.Add('fase-3')
    foreach ($iss in $Issues) { if ($iss.Repo -eq $key) { foreach ($l in $iss.Labels) { if (-not $needed.Contains($l)) { $needed.Add($l) } } } }

    if (-not $repoExists[$key]) {
        Write-Host "  [dry-run] criaria as labels: $($needed -join ', ') e a milestone '$MilestoneTitle'"
        $script:FakeNumber++; $msNumber[$key] = $script:FakeNumber
        continue
    }
    $base = Repo-Path $key
    $existing = @{}
    foreach ($l in (Get-All "$base/labels")) { $existing[$l.name.ToLower()] = $true }
    foreach ($name in $needed) {
        if ($existing.ContainsKey($name.ToLower())) { Write-Host "  já existe: $name"; continue }
        $def = $Labels[$name]
        [void](Invoke-Gh -Method POST -Path "$base/labels" -Payload @{ name = $name; color = $def[0]; description = $def[1] } -Write)
        Write-Host "  label criada: $name"
    }

    $ms = $null
    foreach ($m in (Get-All "$base/milestones?state=all")) { if ($m.title -eq $MilestoneTitle) { $ms = $m; break } }
    if ($ms) {
        Write-Host "  milestone já existe: #$($ms.number)"
        $notes.Add("Milestone ``$MilestoneTitle`` já existia em ``$($r.name)`` (reutilizada).")
    } else {
        $ms = Invoke-Gh -Method POST -Path "$base/milestones" -Payload @{ title = $MilestoneTitle; description = $MilestoneDesc } -Write
        Write-Host "  milestone criada: #$($ms.number)"
    }
    $msNumber[$key] = [int]$ms.number
}

# --- Etapa 4: issues
$numbers = @{}; $urls = @{}; $titles = @{}
$created = 0; $accentsChecked = $false
foreach ($key in $RepoOrder) {
    $r = $Repos[$key]
    $base = Repo-Path $key
    Write-Host "`n== Issues — $($r.name)"
    $byPrefix = @{}
    if ($repoExists[$key]) {
        foreach ($i in (Get-All "$base/issues?state=all")) {
            if (Has-Prop $i 'pull_request') { continue }
            if ($i.title -match '^\[([A-Z0-9]+-\d+)\]') {
                if (-not $byPrefix.ContainsKey($Matches[1])) { $byPrefix[$Matches[1]] = $i }
            }
        }
    }
    foreach ($iss in $Issues) {
        if ($iss.Repo -ne $key) { continue }
        $id = $iss.Id
        $title = "[$id] $($iss.Title)"
        $titles[$id] = $title
        if ($byPrefix.ContainsKey($id)) {
            $ex = $byPrefix[$id]
            $numbers[$id] = [int]$ex.number; $urls[$id] = $ex.html_url
            Write-Host "  já existe: #$($ex.number) $($ex.title)"
            $notes.Add("Issue ``$id`` já existia como $($r.name)#$($ex.number) (reutilizada; corpo conferido no 2º passo).")
            continue
        }
        $payload = @{
            title     = $title
            body      = (Get-Body $iss)
            labels    = [object[]](@('fase-3') + @($iss.Labels))
            milestone = $msNumber[$key]
        }
        try {
            $res = Invoke-Gh -Method POST -Path "$base/issues" -Payload $payload -Write
        } catch {
            Write-Host "  FALHOU: $title`n    $($_.Exception.Message)" -ForegroundColor Red
            $notes.Add("FALHA ao criar ``$id``: $($_.Exception.Message)")
            continue
        }
        $numbers[$id] = [int]$res.number; $urls[$id] = $res.html_url; $created++
        Write-Host "  criada: #$($res.number) $title"
        if (-not $accentsChecked -and -not $DryRun) {
            $back = Invoke-Gh -Method GET -Path "$base/issues/$($res.number)"
            if (-not $back.body.Contains('## Descrição') -or -not $back.title.Contains($iss.Title)) {
                throw "Acentos corrompidos na $($r.name)#$($res.number). Confira a issue e o encoding antes de continuar."
            }
            Write-Host '    acentos conferidos: OK' -ForegroundColor Green
            $accentsChecked = $true
        }
    }
}

# --- Etapa 5: segundo passo — números reais nas dependências
Write-Host "`n== Dependências com números reais"
foreach ($iss in $Issues) {
    $id = $iss.Id
    if (-not $numbers.ContainsKey($id)) { continue }
    $body = Get-Body $iss $numbers
    $n = $numbers[$id]
    $base = Repo-Path $iss.Repo
    if (-not $DryRun) {
        $cur = Invoke-Gh -Method GET -Path "$base/issues/$n"
        if ($cur.body -and ($cur.body -replace "`r`n", "`n") -ceq $body) { continue }
    }
    [void](Invoke-Gh -Method PATCH -Path "$base/issues/$n" -Payload @{ body = $body } -Write)
    Write-Host "  $($Repos[$iss.Repo].name)#$n ($id) atualizada"
}

# --- Etapa 6 (opcional): proteção de main e develop
if ($ProtegerBranches) {
    Write-Host "`n== Proteção de main e develop"
    $protection = @{
        required_status_checks        = $null
        enforce_admins                = $true
        required_pull_request_reviews = @{ required_approving_review_count = $Aprovacoes; dismiss_stale_reviews = $true }
        restrictions                  = $null
        allow_force_pushes            = $false
        allow_deletions               = $false
    }
    foreach ($key in $RepoOrder) {
        foreach ($b in @('main', 'develop')) {
            if (-not $repoExists[$key]) { Write-Host "  [dry-run] protegeria $($Repos[$key].name):$b"; continue }
            [void](Invoke-Gh -Method PUT -Path "$(Repo-Path $key)/branches/$b/protection" -Payload $protection -Write)
            Write-Host "  $($Repos[$key].name):$b protegida ($Aprovacoes aprovação(ões), sem push direto)"
        }
    }
    $notes.Add('Proteção aplicada sem status checks obrigatórios: inclua os checks do CI quando os workflows existirem (ORG-1).')
} else {
    $notes.Add('Branches não protegidas por este script (rode com -ProtegerBranches ou faça na ORG-1).')
}

# --- Etapa 7: plano com links das issues
if (Test-Path $Plano) {
    $planoPath = (Resolve-Path $Plano).Path
    $text = [System.IO.File]::ReadAllText($planoPath, [System.Text.Encoding]::UTF8)
    $idPattern = '\b(INFRA|RDS|LAMBDA|ORG|AUTH|OBS|DBM|PIPE|ARQ|ENT)-\d+\b'
    $parts = [regex]::Split($text, '(?<=\n)')
    $sb = New-Object System.Text.StringBuilder
    foreach ($line in $parts) {
        if ($line.TrimStart().StartsWith('|')) {
            $src = $line
            $line = [regex]::Replace($src, $idPattern, {
                param($m)
                $id = $m.Value
                $prevChar = if ($m.Index -gt 0) { $src[$m.Index - 1] } else { '' }
                if (-not $numbers.ContainsKey($id) -or $prevChar -eq '[' -or $DryRun) { return $id }
                return "[$id]($($urls[$id]))"
            })
        }
        [void]$sb.Append($line)
    }
    $newText = $sb.ToString()
    if ($DryRun) { Write-Host "`n  [dry-run] reescreveria $Plano com os links das issues" }
    elseif ($newText -cne $text) {
        [System.IO.File]::WriteAllText($planoPath, $newText, $Utf8NoBom)
        Write-Host "`n  $Plano atualizado com os links das issues"
    }
} else {
    $notes.Add("``$Plano`` não encontrado: plano não foi atualizado (use -Plano).")
}

# --- Etapa 8: relatório
$rep = New-Object System.Collections.Generic.List[string]
$rep.Add('# Relatório — backlog da Fase 3'); $rep.Add('')
$rep.Add("Milestone ``$MilestoneTitle`` nos 4 repositórios."); $rep.Add('')
foreach ($key in $RepoOrder) {
    $rep.Add("## $($RepoTitles[$key]) — ``$Owner/$($Repos[$key].name)``"); $rep.Add('')
    $rep.Add('| ID do plano | Número | Título | Labels | Link |'); $rep.Add('|---|---|---|---|---|')
    foreach ($iss in $Issues) {
        $id = $iss.Id
        if ($iss.Repo -ne $key -or -not $numbers.ContainsKey($id)) { continue }
        $lbl = (@('fase-3') + @($iss.Labels) | ForEach-Object { "``$_``" }) -join ', '
        $rep.Add("| $id | #$($numbers[$id]) | $($titles[$id]) | $lbl | $($urls[$id]) |")
    }
    $rep.Add('')
}
$rep.Add("Issues criadas nesta execução: $created de $($Issues.Count)."); $rep.Add('')
$rep.Add('## Já existia, foi pulado ou falhou'); $rep.Add('')
if ($notes.Count -eq 0) { $rep.Add('- Nada.') } else { foreach ($x in $notes) { $rep.Add("- $x") } }
$report = ($rep -join "`n") + "`n"
Write-Host "`n$report"
if (-not $DryRun) {
    $dir = Split-Path $Relatorio -Parent
    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
    $relPath = if ([System.IO.Path]::IsPathRooted($Relatorio)) { $Relatorio } else { Join-Path (Get-Location).Path $Relatorio }
    [System.IO.File]::WriteAllText($relPath, $report, $Utf8NoBom)
    Write-Host "Relatório salvo em $Relatorio"
}
