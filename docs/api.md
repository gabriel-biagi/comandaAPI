# API

[← Voltar ao README](../README.md)

## Endpoints principais

Em produção, todas as rotas exigem um [IP permitido](producao.md#restringir-o-acesso-por-ip). As outras redes recebem **403**.

### Autenticação

| Rota | Quem pode usar |
|---|---|
| `POST /api/auth/login` | Qualquer pessoa, dentro do [limite de tentativas](autenticacao.md#regras) |
| `POST /api/auth/logout` | Usuário autenticado |
| `POST /api/auth/refresh` | Quem tem um Refresh Token válido |
| `GET /api/auth/user-logged` | Usuário autenticado |
| `POST /api/auth/register` | Somente `Admin` |
| `POST /api/auth/change-password` | Somente `Admin`, para trocar a própria senha |

### Comandas

| Rota | Quem pode usar |
|---|---|
| `POST /api/comanda` | Usuário autenticado |

O formato da entrada e da resposta está em [Processamento com IA](processamento-ia.md).

O Swagger fica disponível durante o desenvolvimento.

## Tratamento de exceções

A aplicação possui um middleware global que converte exceções conhecidas em respostas HTTP padronizadas.

| Exceção | HTTP |
|---|---:|
| `ValidationException` | 400 |
| `ResourceNotFoundException` | 404 |
| `BusinessException` | 409 |
| `ExternalServiceException` | 502 |
| Exceções inesperadas | 500 |

Exceções inesperadas devolvem uma mensagem genérica; os detalhes ficam apenas no log.

As mensagens de cada falha da Groq estão em [Processamento com IA](processamento-ia.md#falhas-da-groq).
