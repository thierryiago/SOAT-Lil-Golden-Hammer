# RFC-005 — Organização dos repositórios e fluxo de branches

## Status

Aceita

## Contexto

Na Fase 2, aplicação e infraestrutura compartilhavam um repositório e uma esteira. A Fase 3 exige quatro repositórios com CI/CD próprio e um único ambiente persistente de produção. [Plano da Fase 3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/blob/b44f687b7c4ef0825376f8976c001cba83e714c1/draft/plano-fase-3.md)

## Proposta

| Repositório | Responsabilidade |
| --- | --- |
| `SOAT-Lil-Golden-Hammer` | API .NET, testes, imagens, manifests Kubernetes da aplicação, migrations e documentação. |
| `SOAT-Oficina-Infra-K8s` | Bootstrap do state, rede, IAM, EKS e API Gateway. |
| `SOAT-Oficina-Infra-DB` | RDS PostgreSQL, configuração do banco e publicação da credencial no SSM. |
| `SOAT-Oficina-Lambda-Auth` | Função de autenticação, testes, imagem e Terraform da função e da rota `POST /auth/cpf`. |

Banco e Lambda consomem outputs da infraestrutura Kubernetes por `terraform_remote_state`. O state do banco publica as referências que a Lambda precisa para acessar o RDS. O CD da aplicação consome os dados de conexão do cluster e recebe a credencial do banco pelo SSM. Mudanças nos outputs usados por outros repositórios exigem coordenação com os consumidores.

O fluxo de promoção é **branch de trabalho → PR para `develop` → PR de `develop` para `main` → deploy**. As duas branches são protegidas, com revisão e checagens obrigatórias antes do merge. `develop` integra mudanças e usa o LocalStack para validações efêmeras. O merge na `main` dispara o CD para o ambiente `prod` após as checagens e a aprovação do ambiente previstas no plano. O fallback do pipeline é descrito na [RFC-001](rfc-001-nuvem.md).

## Alternativas

1. Quatro repositórios com `develop` para integração e `main` para produção.
2. Monorepo com CI/CD por caminho e uma única branch de integração.
3. Quatro repositórios com um ambiente persistente de homologação além de produção.

## Prós e contras

| Opção | Prós | Contras |
| --- | --- | --- |
| Quatro repositórios e uma produção | Separa responsabilidades e pipelines. A validação efêmera preserva os créditos do laboratório. | Exige coordenar PRs, contratos de state e a ordem de implantação entre repositórios. |
| Monorepo | Permite revisar e integrar alterações acopladas em um único PR. | Acopla as esteiras no mesmo repositório e fica fora do requisito de quatro repositórios. |
| Produção e homologação persistentes | Permite validar integrações em um ambiente compartilhado antes da promoção. | Duplica recursos, custos e operação e ultrapassa o escopo de ambiente único. |

## Decisão

Adotar os quatro repositórios e o fluxo de promoção em duas etapas, com produção a partir da `main`. A automação do fluxo é acompanhada na ORG-1 e na INFRA-3. Formalizar a separação dos repositórios e os contratos de remote state no ADR 0008. [ORG-1](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/167) · [INFRA-3](https://github.com/thierryiago/SOAT-Oficina-Infra-K8s/issues/3) · [ARQ-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/184)
