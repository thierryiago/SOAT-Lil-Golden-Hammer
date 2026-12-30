# RFC-001 — AWS Academy e LocalStack

## Status

Aceita

## Contexto

Na Fase 2, o CD provisionava EKS e RDS em um LocalStack efêmero no runner. A Fase 3 prevê um ambiente de produção na AWS Academy e precisa preservar a validação sem credenciais reais. O Learner Lab usa credenciais temporárias e restringe a criação de roles IAM. [Pipeline da Fase 2](../../.github/workflows/pipeline.yml) · [Plano da Fase 3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/blob/b44f687b7c4ef0825376f8976c001cba83e714c1/draft/plano-fase-3.md)

## Proposta

Usar a AWS Academy em `us-east-1` para produção e o LocalStack para desenvolvimento e validações efêmeras. A flag `cloud_provider` nos repositórios Terraform aceita `aws` e `localstack`. Nos workflows, `CLOUD_PROVIDER` seleciona o destino, com `aws` como padrão previsto para o CD da `main` e `localstack` nas validações de PR. O Terraform usa um backend S3 por provedor, com state separado.

| Modo | Credenciais e endpoints | IAM |
| --- | --- | --- |
| `aws` | Credenciais temporárias pela cadeia padrão e endpoints da AWS | `LabRole` existente para EKS, nodes e Lambda |
| `localstack` | Credenciais fictícias e endpoints do emulador | Roles criadas pelo Terraform quando exigidas |

No CD para AWS, verificar a sessão com `aws sts get-caller-identity` antes de provisionar. Credenciais expiradas interrompem o deploy. É possível validar no LocalStack enquanto o laboratório estiver indisponível. [ORG-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/190) · [INFRA-8](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/8)

O link do deploy só funciona enquanto o Learner Lab estiver ativo. Com a sessão encerrada, novos deploys falham e os recursos que permanecem provisionados ainda podem consumir créditos.

## Alternativas

1. AWS Academy para produção e LocalStack selecionável pela flag.
2. LocalStack como único destino, seguindo a Fase 2.
3. AWS Academy como único destino, inclusive para validação de PR.

## Prós e contras

| Opção | Prós | Contras |
| --- | --- | --- |
| AWS Academy e LocalStack | Permite validar a integração na nuvem real e reproduzir a infraestrutura sem uma sessão do lab. | Exige cuidar de dois backends e testar diferenças de IAM, rede e comportamento dos serviços. |
| Só LocalStack | Reproduz o ambiente com Docker e preserva os créditos do Academy. | Depende da cobertura do emulador e deixa permissões e conectividade reais sem validação. |
| Só AWS Academy | Exercita os serviços reais em todas as validações. | PRs dependem de uma sessão ativa, de permissões e de créditos do laboratório. |

## Decisão

Adotar AWS Academy com LocalStack selecionável, conforme o plano da Fase 3. A escolha do provedor foi definida. A liberação de produção depende das verificações na conta do laboratório descritas abaixo. O padrão permanente de seleção de provedor segue para o ADR 0006, que substitui o ADR 0003 da Fase 2. [ARQ-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/184)

### Resultado registrado da INFRA-2

A INFRA-2 foi encerrada com a flag implementada e o spike no Learner Lab pendente. No LocalStack, o `apply` com Kubernetes 1.36 deixou os nodes `Ready` e o `plan` do banco consumiu o state do cluster. O `destroy` final foi interrompido quando o container foi parado. No cenário `aws` simulado com `mock_provider`, o cluster e os nodes usaram a `LabRole` sem criar roles. A configuração exclui `use1-az3` da seleção de sub-redes do EKS. [PR da INFRA-2](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/pull/12) · [Registro na ARQ-3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/183#issuecomment-7608417526)

| Verificação no Learner Lab | Resultado registrado |
| --- | --- |
| `terraform plan` e `apply` reais com EKS e nodes usando `LabRole` | Pendentes. O uso da role foi confirmado na simulação. |
| Criação e chamada de uma rota do API Gateway HTTP | Pendente. |
| Criação e invocação da Lambda com `LabRole` | Pendentes. |
| Escrita e leitura de um `SecureString` no SSM Parameter Store | Pendentes. |

O resultado do spike real ficará nesta seção quando houver evidência da execução. A validação de rede e EKS na AWS real também é acompanhada na INFRA-9. [INFRA-2](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/2) · [INFRA-9](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/9)
