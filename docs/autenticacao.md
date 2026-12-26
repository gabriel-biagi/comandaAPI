# Autenticação

[← Voltar ao README](../README.md)

A API utiliza **ASP.NET Core Identity + JWT + Refresh Token**.

## Fluxo

```text
Login
  ↓
Access Token + Refresh Token
  ↓
Cookies HttpOnly
  ↓
Requisições autenticadas
  ↓
Access Token expira
  ↓
Frontend recebe 401
  ↓
/api/auth/refresh
  ↓
Novos tokens + rotação do Refresh Token
```

## Regras

- Access Token: **15 minutos**
- Refresh Token: **7 dias**
- Tokens armazenados em cookies `HttpOnly`
- Refresh Tokens persistidos no SQLite apenas como hash SHA-256
- Rotação do Refresh Token após utilização
- Em produção, só os [IPs permitidos](producao.md#restringir-o-acesso-por-ip) acessam o sistema, inclusive a tela de login. Os outros recebem **403**
- Conta bloqueada por **5 minutos** após **5 senhas erradas**; sessões já abertas continuam funcionando
- Até **10 tentativas de login em 15 minutos por IP**, certas ou erradas. Aparelhos no mesmo Wi-Fi contam juntos. Acima disso, a API responde **429** e registra o IP no log; sessões já abertas continuam funcionando
- Logout e troca de senha encerram as sessões do usuário em **todos os aparelhos**
- Roles através do ASP.NET Core Identity
- Endpoints protegidos com `[Authorize]`

O usuário `Admin` inicial e as roles `Admin` e `Employee` são criados através do **Identity Seeder**, evitando depender de credenciais fixas no código. Usuários cadastrados por `/api/auth/register` recebem a role `Employee`. Cadastrar usuários e trocar a senha exige a role `Admin`.

> Ao encerrar as sessões, um Access Token já emitido para outro aparelho ainda vale até expirar, em no máximo 15 minutos. Depois disso, é preciso entrar novamente.

Para ajustar o limite por IP e conferi-lo no servidor, veja [Produção](producao.md#conferir-o-limite-de-login).
