# ComandaAPI

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square)
![License](https://img.shields.io/badge/license-MIT-green?style=flat-square)
![Status](https://img.shields.io/badge/status-MVP%20funcional-brightgreen?style=flat-square)
![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Linux-blue?style=flat-square)

API para transformar mensagens desestruturadas de pedidos em comandas organizadas, utilizando **IA para extração de dados**, autenticação segura e integração com **impressoras térmicas Bluetooth**.

O projeto nasceu de uma necessidade real em uma açaiteria: reduzir o trabalho manual de interpretar pedidos recebidos pelo WhatsApp, revisar as informações e preparar a comanda para impressão.

> **MVP funcional e validado em ambiente real**, incluindo processamento, revisão e impressão térmica. A impressão mudou depois dessa validação, e a versão atual ainda não foi testada no papel.

**Open-source • MIT License**

---

## Como funciona

1. O operador cola a mensagem do cliente, e a IA extrai nome, pedidos, valor, pagamento e endereço.
2. O operador revisa e corrige os dados, ou preenche a comanda à mão se a IA falhar.
3. A comanda é impressa em uma impressora Bluetooth, através do aplicativo RawBT.

O acesso exige login, e a interface funciona no computador e no celular. Veja a [lista completa de funcionalidades](docs/projeto.md#funcionalidades).

---

## Executando o projeto

### Pré-requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- EF Core CLI para criar o banco: `dotnet tool install --global dotnet-ef --version "10.*"`
- Chave da [Groq Cloud API](https://console.groq.com/)
- Opcional: RawBT + impressora Bluetooth ESC/POS

### Configuração

A partir da raiz do repositório, entre na pasta da API e utilize **User Secrets** para informações sensíveis:

```bash
cd src/comandaAPI
dotnet user-secrets set "GroqApiKey" "SUA_CHAVE"
dotnet user-secrets set "JWT:SecretKey" "SUA_CHAVE_JWT"
dotnet user-secrets set "Admin:Username" "SEU_ADMIN"
dotnet user-secrets set "Admin:Password" "SUA_SENHA"
```

`JWT:SecretKey` precisa ter pelo menos 32 bytes. As configurações que não são sensíveis (emissor, audiência, validade dos tokens e limite de login) ficam em `src/comandaAPI/appsettings.json`.

Se alguma configuração obrigatória estiver ausente ou inválida, a API não inicia e informa quais corrigir.

> **Nunca adicione chaves de API, senhas, tokens ou outros secrets diretamente ao repositório.**

### Criar o banco

Ainda em `src/comandaAPI`, aplique as migrations. Repita o comando sempre que houver uma migration nova:

```bash
dotnet ef database update
```

O banco é o `comanda.db` dessa pasta. Se ele não existir ou tiver migrations pendentes, a API não inicia e informa o caminho que procurou.

### Executar

Ainda em `src/comandaAPI`:

```bash
dotnet run --launch-profile http
```

A interface fica em `http://localhost:5084`.

Durante o desenvolvimento, a aplicação pode ser acessada localmente ou através do IP da máquina na rede local para testes em dispositivos móveis.

O Swagger fica disponível durante o desenvolvimento.

### Testes

A partir da raiz do repositório:

```bash
dotnet test tests/comandaAPI.Tests
```

### Produção

Para publicar em um servidor, siga [Produção](docs/producao.md): variáveis de ambiente, banco de dados, HTTPS e backup.

---

## Documentação

| Documento | Conteúdo |
|---|---|
| [Arquitetura](docs/arquitetura.md) | Diagrama, fluxo, stack, pastas, responsabilidades e persistência |
| [Processamento com IA](docs/processamento-ia.md) | Entrada e resposta, limite de texto e falhas da Groq |
| [Autenticação](docs/autenticacao.md) | Sessões, bloqueio de conta, limite por IP e perfis |
| [API](docs/api.md) | Rotas, quem pode usar cada uma e códigos de erro |
| [Impressão térmica](docs/impressao.md) | Envio ao RawBT, formato do texto e reimpressão |
| [Produção](docs/producao.md) | Variáveis de ambiente, publicação, banco, HTTPS e backup |
| [Sobre o projeto](docs/projeto.md) | Status, funcionalidades e próximos passos |

---

## Licença

Este projeto está licenciado sob a **MIT License**.

Consulte o arquivo [`LICENSE`](./LICENSE) para obter os termos completos da licença.
