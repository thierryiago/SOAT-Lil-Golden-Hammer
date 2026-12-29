# Executar o ambiente completo com Terraform

Este guia sobe a Oficina do zero na sua máquina: rede, cluster Kubernetes, banco e API. A infraestrutura é criada pelo Terraform no **LocalStack**, sem usar a AWS real. A API é implantada no cluster com `kubectl`, porque o Terraform não gerencia os workloads.

| Ordem | Repositório | Branch | O que cria | State no bucket `oficina-tfstate-local` |
|---|---|---|---|---|
| 1 | `SOAT-Oficina-Infra-K8s` | `feature/infra-1-estrutura-repositorio` | Bucket do state, VPC, subnets, IAM e EKS | `infra-k8s/terraform.tfstate` |
| 2 | `SOAT-Oficina-Infra-DB` | `feature/rds-finalizacao-banco` | RDS PostgreSQL 16, security groups e parâmetro no SSM | `infra-db/terraform.tfstate` |
| 3 | `SOAT-Fase-1-Lil-Golden-Hammer` (aplicação) | `main` | Secrets, migrations, API e Mailpit no cluster | não usa Terraform |
| – | `SOAT-Oficina-Lambda-Auth` | – | [Será incluído depois](#lambda-de-autenticação) | – |

A ordem é obrigatória: o banco lê a rede no state do Infra-K8s, e a aplicação precisa do cluster e do banco.

> **Não rode o Terraform da pasta `infra/` da aplicação.** Ele é da Fase 2 e cria recursos com os mesmos nomes (`oficina-local-*`), em conflito com os dos repositórios novos.

## 1. Pré-requisitos

| Ferramenta | Observação |
|---|---|
| Docker Desktop | Em execução, com containers Linux |
| Terraform ≥ 1.10 | O CI do banco usa a 1.16.4 |
| `kubectl` | O Kustomize embutido é suficiente |
| PowerShell | Os scripts são `.ps1`; funciona no Windows PowerShell 5.1 |
| Git | – |

Não é preciso instalar a AWS CLI. Você também precisa de duas credenciais:

- **Auth token do LocalStack**, de um plano que inclua EKS e RDS.
- **Access token do Docker Hub** com permissão de leitura no repositório privado `thierryiago27/fiap-oficina-image-docker-hub`.

## 2. Clonar os repositórios

Clone os três na mesma pasta:

```powershell
git clone -b feature/infra-1-estrutura-repositorio https://github.com/thierryiago/SOAT-Oficina-Infra-K8s.git
git clone -b feature/rds-finalizacao-banco https://github.com/thierryiago/SOAT-Oficina-Infra-DB.git
git clone -b main https://github.com/thierryiago/SOAT-Fase-1-Lil-Golden-Hammer.git
```

## 3. Variáveis e arquivos

### Variáveis de ambiente

Abra o PowerShell na pasta que contém os três repositórios e defina:

```powershell
# Caminhos usados nos comandos deste guia
$K8S = "$PWD\SOAT-Oficina-Infra-K8s"
$DB  = "$PWD\SOAT-Oficina-Infra-DB"
$APP = "$PWD\SOAT-Fase-1-Lil-Golden-Hammer"   # ajuste se a sua pasta tiver outro nome

# Credenciais
$env:LOCALSTACK_AUTH_TOKEN = "<auth token do LocalStack>"
$env:DOCKERHUB_USERNAME    = "<usuário do Docker Hub>"
$env:DOCKERHUB_TOKEN       = "<access token de leitura>"
```

Elas valem só para esse terminal. Execute os próximos passos nele ou defina tudo de novo em um terminal novo.

| Variável | Obrigatória | Usada em | Valor |
|---|---|---|---|
| `LOCALSTACK_AUTH_TOKEN` | Sim | Passo 4 | Painel do LocalStack |
| `DOCKERHUB_USERNAME`, `DOCKERHUB_TOKEN` | Sim | Passo 8 | Conta e access token do Docker Hub |
| `ConnectionStrings__Database` | Sim | Passo 8 | Montada a partir do output do banco |
| `KUBECONFIG` | Sim | Passos 7 a 10 | Definida pelo `kubeconfig.ps1` |
| `Jwt__SigningKey` | Não | Passo 8 | Pelo menos 32 bytes; gerada se ausente |
| `Webhooks__BudgetDecisionToken` | Não | Passo 8 | Gerado se ausente |
| `Smtp__Username`, `Smtp__Password` | Não | Passo 8 | Só para um SMTP real; o Mailpit não usa |

`AWS_REGION`, `AWS_DEFAULT_REGION` e as credenciais da AWS **não são necessárias**. A região (`us-east-1`) e as credenciais fictícias (`test`/`test`) já estão na configuração do Terraform.

### Arquivos a copiar

```powershell
Copy-Item "$K8S\terraform.tfvars.example" "$K8S\terraform.tfvars"
Copy-Item "$DB\terraform.tfvars.example"  "$DB\terraform.tfvars"
```

Os exemplos já vêm prontos para o LocalStack, então não é preciso editar nada. Os `terraform.tfvars` não são versionados.

| Variável do `terraform.tfvars` | Valor | Repositório |
|---|---|---|
| `cloud_provider` | `localstack` | Só Infra-DB |
| `localstack_endpoint` | `http://localhost:4566` | Os dois |
| `aws_region` | `us-east-1` | Os dois |
| `project` | `oficina` | Os dois |
| `environment` | `local` | Os dois |

Mantenha `project` e `environment` iguais nos dois repositórios. Juntos, eles formam o nome do cluster (`oficina-local`), que é o padrão do `kubeconfig.ps1`.

O `backend/localstack.s3.tfbackend` já é versionado nos dois repositórios e não precisa ser copiado.

### Valores que passam de um repositório para outro

| Valor | Origem | Destino | Como passa |
|---|---|---|---|
| `vpc_id`, `private_subnet_ids`, `cluster_security_group_id` | Infra-K8s | Infra-DB | Automático, por `terraform_remote_state` |
| `db_connection_string` | Infra-DB | Aplicação | **Manual**, no [passo 8](#8-criar-os-secrets) |

## 4. Subir o LocalStack

```powershell
docker run -d --name localstack `
  -p 4566:4566 -p 4510-4559:4510-4559 `
  -e LOCALSTACK_AUTH_TOKEN=$env:LOCALSTACK_AUTH_TOKEN `
  -v /var/run/docker.sock:/var/run/docker.sock `
  -v localstack-data:/var/lib/localstack `
  localstack/localstack:2026.9.1
```

- **Faixa `4510-4559`:** é por onde o banco fica acessível.
- **Socket do Docker:** o EKS do LocalStack cria um cluster k3d em containers vizinhos.

Confira se o LocalStack respondeu. `eks` e `rds` devem estar `available` ou `running`:

```powershell
(Invoke-RestMethod http://localhost:4566/_localstack/health).services | Select-Object eks, rds, s3, ssm
```

## 5. Criar o bucket, a rede e o cluster

> **Mantenha as aspas** em `"-chdir=..."` e `"-backend-config=..."`. Sem elas, o Windows PowerShell pode cortar o argumento no primeiro ponto, e o Terraform falha.

Primeiro, o bucket do state. Ele é compartilhado, então só é criado aqui:

```powershell
terraform "-chdir=$K8S\bootstrap" init
terraform "-chdir=$K8S\bootstrap" apply
```

Depois, a rede e o cluster:

```powershell
terraform "-chdir=$K8S" init "-backend-config=backend/localstack.s3.tfbackend"
terraform "-chdir=$K8S" plan
terraform "-chdir=$K8S" apply
```

Confira:

```powershell
terraform "-chdir=$K8S" output cluster_name    # "oficina-local"
```

## 6. Criar o banco

```powershell
terraform "-chdir=$DB" init "-backend-config=backend/localstack.s3.tfbackend"
terraform "-chdir=$DB" plan
terraform "-chdir=$DB" apply
```

A senha é gerada pelo Terraform e não precisa ser informada. Para testar a conexão:

```powershell
$dbPort = terraform "-chdir=$DB" output -raw db_port
$dbUser = terraform "-chdir=$DB" output -raw db_username
$dbName = terraform "-chdir=$DB" output -raw db_name
$env:PGPASSWORD = terraform "-chdir=$DB" output -raw db_password
docker run --rm -e PGPASSWORD postgres:16-alpine psql -h host.docker.internal -p $dbPort -U $dbUser -d $dbName -c "select version();"
Remove-Item Env:PGPASSWORD
```

## 7. Conectar o `kubectl` ao cluster

Execute com o ponto na frente, para que o `KUBECONFIG` valha no terminal atual:

```powershell
. "$K8S\scripts\kubeconfig.ps1"
kubectl get nodes
```

Devem aparecer três nós `Ready`: um server e dois agents. O arquivo é gravado em `%USERPROFILE%\kubeconfig-oficina`, sem alterar o seu `~/.kube/config`.

## 8. Criar os Secrets

A partir daqui, os comandos rodam na pasta da aplicação:

```powershell
Set-Location $APP
```

Monte a connection string com o output do banco e crie o Secret da API:

```powershell
$conn = terraform "-chdir=$DB" output -raw db_connection_string
$env:ConnectionStrings__Database = ($conn -replace "Host=[^;]*", "Host=host.k3d.internal") + ";SSL Mode=Disable"

.\k8s\scripts\create-secrets.ps1 -DryRun    # opcional: mostra as chaves com os valores mascarados
.\k8s\scripts\create-secrets.ps1

Remove-Item Env:ConnectionStrings__Database
```

- **Por que definir a variável:** sem ela, o script procura a connection string na pasta `infra/` da Fase 2 e falha.
- **`Host=host.k3d.internal`:** o output traz `localhost`, que dentro de um pod é o próprio pod.
- **`SSL Mode=Disable`:** o proxy do Postgres no LocalStack pode derrubar a porta do banco quando um handshake TLS é interrompido.

Crie também o Secret usado para baixar as imagens do Docker Hub:

```powershell
.\k8s\scripts\create-pull-secret.ps1
```

## 9. Aplicar as migrations e a API

Comece pelas migrations e só siga se a saída terminar com `Migrations aplicadas com sucesso.`:

```powershell
.\k8s\scripts\run-migrations.ps1
```

Depois, a API e o Mailpit:

```powershell
.\k8s\scripts\deploy-api.ps1
.\k8s\scripts\run-seed.ps1          # opcional: dados de demonstração
```

Por padrão, os scripts usam a última imagem publicada pela `main` (`latest`). Para fixar uma versão, passe `-ImageTag <sha7>` ao `run-migrations.ps1` e ao `deploy-api.ps1`.

## 10. Verificar

```powershell
kubectl -n oficina get pods,svc,hpa
```

O `EXTERNAL-IP` da API fica em `<pending>`, o que é esperado no LocalStack. O acesso é por `port-forward`, que ocupa o terminal. Abra um terminal novo para cada um:

```powershell
$env:KUBECONFIG = "$HOME\kubeconfig-oficina"
kubectl -n oficina port-forward svc/oficina-api 8080:80
```

```powershell
$env:KUBECONFIG = "$HOME\kubeconfig-oficina"
kubectl -n oficina port-forward svc/mailpit 8025:8025
```

| Endereço | Esperado |
|---|---|
| <http://localhost:8080/health/ready> | Status 200; confirma também o acesso ao banco |
| <http://localhost:8080/swagger> | Swagger da API |
| <http://localhost:8025> | E-mails enviados pela API |

Para testar o fluxo de negócio completo, rode na pasta da aplicação, no terminal dos passos anteriores:

```powershell
.\k8s\e2e\run-e2e.ps1
```

## Depois de reiniciar o LocalStack

O LocalStack roda sem persistência, mesmo com o volume `localstack-data`. Se o container parar ou for recriado, o bucket, os states e os recursos se perdem. Para recomeçar:

1. Remova o LocalStack e os containers k3d que sobraram. **O segundo comando apaga o cluster `oficina-local` e tudo o que está nele:**

   ```powershell
   docker rm -f localstack
   docker ps -aq --filter "name=k3d-oficina-local" | ForEach-Object { docker rm -f $_ }
   ```

2. Apague o state local do bootstrap, que aponta para um bucket que não existe mais:

   ```powershell
   Remove-Item "$K8S\bootstrap\terraform.tfstate*"
   ```

3. Repita os passos 4 a 10. Os `terraform.tfvars` continuam válidos.

## Destruir o ambiente

Siga a ordem inversa da criação, porque o destroy do banco ainda lê o state da rede. Só avance se o comando anterior terminar sem erro:

```powershell
kubectl delete namespace oficina
terraform "-chdir=$DB" destroy
terraform "-chdir=$K8S" destroy
```

Por fim, remova o LocalStack e o state local do bootstrap:

```powershell
docker rm -f localstack
Remove-Item "$K8S\bootstrap\terraform.tfstate*"
```

Não é preciso rodar `destroy` no bootstrap: o bucket some com o container. Como ele é versionado e guarda os states, o `destroy` tende a falhar por não estar vazio.

## Problemas comuns

| Sintoma | Causa | Solução |
|---|---|---|
| `Too many command line arguments` ou arquivo de backend não encontrado | Argumento sem aspas no PowerShell | Use `"-chdir=..."` e `"-backend-config=..."` |
| `NoSuchBucket` no `init` | Bootstrap não executado ou LocalStack reiniciado | Refaça o passo 5; se reiniciou, siga [esta seção](#depois-de-reiniciar-o-localstack) |
| `connection refused` em `localhost:4566` | LocalStack parado | Confira `docker ps` e o passo 4 |
| Cluster em `FAILED` ou `Docker not available` no log | Socket do Docker não montado | Recrie o container com o comando do passo 4 |
| EKS ou RDS indisponível | Token do LocalStack ausente ou inválido | Corrija `LOCALSTACK_AUTH_TOKEN` e recrie o container |
| Banco falha ao ler `vpc_id` ou o state da rede | Infra-K8s não aplicado | Execute o passo 5 antes do 6 |
| Recurso já existe (`AlreadyExists`) | O `infra/` da Fase 2 foi aplicado no mesmo LocalStack | Recomece com um LocalStack limpo |
| `kubectl` recusa a conexão em `127.0.0.1:<porta>` | Cluster recriado; a porta mudou | Rode o `kubeconfig.ps1` de novo (passo 7) |
| `Não foi possível ler db_connection_string do Terraform` | `ConnectionStrings__Database` não definida | Refaça o passo 8 |
| `ImagePullBackOff` | Token do Docker Hub inválido ou tag inexistente | Confira a tag, corrija as variáveis e rode `create-pull-secret.ps1` |
| API não fica pronta depois de recriar o banco | O Secret tem a porta ou a senha antiga | Refaça o passo 8, rode as migrations e reinicie a API com `kubectl -n oficina rollout restart deployment/oficina-api` |

## Limitações atuais

- **AWS Academy:** o ambiente completo só roda no LocalStack. O Infra-DB já aceita `cloud_provider = "aws"`, mas o Infra-K8s ainda não.
- **Connection string:** a cópia manual do passo 8 existe porque o `create-secrets.ps1` ainda lê o `infra/` da Fase 2.

## Lambda de autenticação

A incluir quando o `SOAT-Oficina-Lambda-Auth` tiver Terraform. Ela será aplicada depois do banco e destruída antes dele.
