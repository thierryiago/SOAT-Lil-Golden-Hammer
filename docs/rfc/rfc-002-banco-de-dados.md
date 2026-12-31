# RFC-002 — Banco de dados

## Status

Aceita

## Contexto

Ordens de serviço, orçamentos, estoque e histórico têm relações que precisam ser preservadas nas atualizações. A Oficina já usa PostgreSQL com EF Core e Npgsql. A Fase 3 exige banco gerenciado e mantém a validação local com o mesmo motor. [Modelo relacional](../diagrama-classes-banco.md)

## Proposta

Manter PostgreSQL 16 no Amazon RDS, em sub-redes privadas, com acesso de rede restrito ao cluster e à Lambda. Usar PostgreSQL no Docker Compose para desenvolvimento e RDS emulado no LocalStack para validar a infraestrutura. O repositório de banco provisiona a instância e publica a conexão como `SecureString` no SSM Parameter Store. A aplicação mantém o modelo EF Core e aplica as migrations por Job antes do rollout da API. [Infraestrutura do banco](https://github.com/thierryiago/SOAT-Oficina-Infra-DB) · [Bundle de migrations](../../README.md#imagem-de-migração-bundle)

## Alternativas

1. PostgreSQL gerenciado no Amazon RDS.
2. PostgreSQL autogerenciado no Kubernetes com volume persistente.
3. Banco NoSQL com remodelagem dos dados e dos repositórios.

## Prós e contras

| Opção | Prós | Contras |
| --- | --- | --- |
| RDS PostgreSQL | Preserva chaves estrangeiras, restrições, transações e migrations existentes. O serviço gerencia a instância. | Consome créditos do laboratório e exige configuração de rede, credenciais e backups. |
| PostgreSQL no Kubernetes | Preserva o motor e concentra a infraestrutura no cluster. | A equipe assume operação, atualizações, backups e recuperação. Fica fora do requisito de banco gerenciado. |
| NoSQL | Permite modelar dados em torno de padrões de acesso específicos. | Exige reescrever persistência, consultas e migrations, além de preservar as invariantes relacionais na aplicação. |

## Decisão

Manter PostgreSQL 16 no RDS pela compatibilidade com o modelo relacional e as migrations já adotadas, atendendo ao requisito de banco gerenciado. A escolha do motor e a separação entre migrations e rollout são decisões permanentes para a ARQ-4. A validação do RDS na AWS Academy e da publicação e leitura de credenciais continua nas tarefas de infraestrutura. [RDS-6](https://github.com/thierryiago/SOAT-Oficina-Infra-DB/issues/9) · [ARQ-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/184)
