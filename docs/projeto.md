# Sobre o projeto

[← Voltar ao README](../README.md)

## Status

**MVP funcional, validado em ambiente real.** A impressão mudou depois dessa validação, e a versão atual [ainda não foi testada no papel](impressao.md).

## Funcionalidades

### Pedidos

- Processamento de mensagens de pedidos com IA
- Extração de cliente, pedidos, tamanhos, acompanhamentos, valor, pagamento e endereço
- Resposta estruturada em JSON
- Limite de tamanho da mensagem
- Revisão e edição da comanda antes da impressão
- Adição e remoção de pedidos e acompanhamentos
- Preenchimento manual da comanda quando a IA falha ou não encontra o pedido
- Interface responsiva para desktop e dispositivos móveis

### Impressão

- Aviso de dados não informados antes de imprimir, com confirmação
- Geração de comandas em **texto simples com linhas de 32 colunas**
- Impressão Bluetooth através do **RawBT**, com opção de imprimir novamente

### Autenticação

- Autenticação e autorização com **ASP.NET Core Identity + JWT**
- Access Token e Refresh Token em **cookies HttpOnly**
- Renovação automática e rotação de Refresh Tokens
- Persistência de Refresh Tokens com Entity Framework Core, apenas como hash
- Bloqueio de conta por tentativas de login
- Acesso restrito aos IPs permitidos
- Limite de tentativas de login por IP
- Encerramento de sessões em todos os aparelhos
- Bootstrap automático do usuário `Admin` e das roles `Admin` e `Employee`

### API e dados

- API REST com ASP.NET Core
- Separação Controller / Service e Repository para Refresh Tokens
- SQLite + Entity Framework Core
- Caminho do banco configurável, verificado ao iniciar
- Tratamento global de exceções
- Tratamento específico para falhas de serviços externos
- Logs estruturados para investigação de erros da Groq
- Swagger/OpenAPI para documentação da API

## Próximos passos

- [ ] Painel administrativo, restrito ao `Admin`, para criar usuários e trocar senhas diretamente
- [ ] Logins ativos no painel administrativo, para identificar acessos externos
- [ ] Limpeza dos Refresh Tokens expirados
- [ ] Histórico de comandas
- [ ] Refinamento dos prompts e validação da resposta da IA
