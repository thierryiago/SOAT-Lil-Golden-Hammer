# RFC-003 — Estratégia de autenticação

## Status

Proposta

## Contexto

O cliente precisa se identificar por CPF para acompanhar suas ordens de serviço e decidir sobre seus orçamentos. A API já valida tokens de cliente e de administrador e verifica o vínculo entre o cliente e o recurso. O plano deixa em revisão a escolha do emissor e do ponto de validação para o fluxo completo. [Rotas e perfis de acesso](../../README.md#-autenticação-e-autorização) · [Plano da Fase 3](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/blob/b44f687b7c4ef0825376f8976c001cba83e714c1/draft/plano-fase-3.md)

## Proposta

Encaminhar `POST /auth/cpf` do API Gateway HTTP para a Lambda. A função consulta o cliente ativo e emite um JWT HS256 com validade padrão de 120 minutos, configurável na Lambda por `JWT_EXPIRATION_MINUTES`. O token contém `sub` com o ID do cliente, `role=customer`, `iss`, `aud` e `exp`. CPF e e-mail ficam fora do token. API e Lambda compartilham a chave de assinatura, com entrega prevista pelo SSM. Nas chamadas com `Authorization: Bearer`, a API valida assinatura, emissor, audiência e validade do token, aplica a política de perfil e verifica se o recurso pertence ao cliente. A emissão administrativa continua na API e exige a credencial do cliente técnico. [Configuração JWT da API](../../src/Oficina.Api/Program.cs) · [Emissão de JWT na Lambda](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/pull/12)

## Alternativas

1. Lambda emissora com JWT HS256 validado pela API.
2. Authorizer no API Gateway. O authorizer JWT nativo do HTTP API valida assinaturas RSA por chave pública em JWKS. Para manter HS256 no gateway, seria preciso um Lambda authorizer personalizado. A API ainda aplicaria as regras de acesso a cada ordem ou orçamento. [Authorizer JWT do API Gateway](https://docs.aws.amazon.com/apigateway/latest/developerguide/http-api-jwt-authorizer.html)
3. Amazon Cognito User Pools como emissor, com integração ao gateway e vínculo entre a identidade do Cognito e o cadastro da oficina.

## Prós e contras

| Opção | Prós | Contras |
| --- | --- | --- |
| HS256 na API | Reaproveita o middleware e as políticas atuais. Funciona nos testes da API sem depender do gateway. | Emissor e API compartilham um segredo de assinatura e precisam coordenar sua rotação. Requisições com token inválido chegam à API. |
| Authorizer no gateway | Rejeita requisições inválidas antes do backend e centraliza a validação de entrada. | O authorizer nativo exige mudar o contrato de assinatura e manter JWKS. A alternativa personalizada acrescenta função, configuração de cache e operação. |
| Cognito | Gerencia contas, emissão de tokens e rotação de chaves. Permite evoluir para autenticação multifator. | Introduz gestão de usuários e exige redesenhar a identificação por CPF e o vínculo com os clientes existentes. |

## Decisão

Recomendar Lambda com HS256 e validação na API para a Fase 3, reaproveitando o contrato já usado nos testes e nas políticas de autorização. A aceitação depende da revisão da estratégia completa e da confirmação do fluxo `POST /auth/cpf` → token → rota protegida, incluindo a entrega da chave à Lambda e à API. Se aceita como permanente, registrar o emissor, a fronteira de validação e a autorização por recurso no ADR. [LAMBDA-4](https://github.com/thierryiago/SOAT-Oficina-Lambda-Auth/issues/4) · [ARQ-4](https://github.com/thierryiago/SOAT-Lil-Golden-Hammer/issues/184)
