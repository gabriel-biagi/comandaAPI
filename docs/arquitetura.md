# Arquitetura

[← Voltar ao README](../README.md)

```mermaid
flowchart LR
    operador([Operador])
    groq["Groq Cloud API"]
    banco[("SQLite<br/>usuários e sessões")]
    impressora["Impressora térmica"]

    subgraph aparelho["Aparelho do operador"]
        frontend["Frontend<br/>index.html, app.js, impressao.js"]
        rawbt["RawBT"]
    end

    subgraph api["ComandaAPI"]
        pipeline["IPs permitidos, limite de login,<br/>autenticação e tratamento de erros"]
        auth["AuthController"]
        comanda["ComandaController"]
        token["TokenService"]
        identity["ASP.NET Core Identity"]
        repo["RefreshTokenRepository"]
        servico["ComandaService"]
        contexto["ComandaDbContext"]
    end

    operador --> frontend
    frontend -->|"HTTPS + cookies"| pipeline
    pipeline --> auth
    pipeline --> comanda
    auth --> token
    auth --> identity
    auth --> repo
    identity --> contexto
    repo --> contexto
    contexto --> banco
    comanda --> servico
    servico -->|HTTPS| groq
    frontend -->|"rawbt:base64"| rawbt
    rawbt -->|Bluetooth| impressora
```

A própria API entrega os arquivos do frontend, que ficam em `wwwroot`.

## Como funciona

```text
Mensagem do cliente
        ↓
Frontend Web
        ↓
ASP.NET Core Web API
        ↓
ComandaController
        ↓
IComandaService / ComandaService
        ↓
Groq Cloud API
        ↓
JSON estruturado
        ↓
Revisão e edição pelo usuário
        ↓
Texto da comanda
        ↓
RawBT → Impressora Bluetooth
```

A IA atua como **extratora de informações**. O resultado passa por uma etapa de revisão antes da impressão, permitindo que o operador corrija ou complemente os dados.

## Stack

### Backend

- C#
- .NET 10
- ASP.NET Core Web API
- ASP.NET Core Identity
- Entity Framework Core
- SQLite
- JWT

### Integrações

- Groq Cloud API
- `openai/gpt-oss-120b`
- RawBT
- Impressoras térmicas ESC/POS

### Frontend

- HTML5
- CSS3
- JavaScript

### Ferramentas

- Swagger / OpenAPI
- Git / GitHub
- Rider

## Estrutura de pastas

O projeto utiliza uma separação de responsabilidades baseada em **Controllers, Services, Repositories, Infrastructure e Middleware**.

```text
comandaAPI/
│
├── src/
│   └── comandaAPI/                      # Projeto principal da API
│       ├── Controllers/
│       │   ├── AuthController.cs
│       │   └── ComandaController.cs
│       │
│       ├── Services/
│       │   ├── ComandaService.cs
│       │   ├── TokenService.cs
│       │   └── Interfaces/
│       │
│       ├── Infrastructure/
│       │   ├── Configuration/           # Validação das configurações, IPs permitidos e limite de login
│       │   ├── Data/
│       │   │   ├── Context/
│       │   │   ├── Entities/
│       │   │   └── Seed/
│       │   └── Repositories/
│       │
│       ├── Domain/
│       │   └── Exception/
│       │
│       ├── Middlewares/
│       ├── Models/
│       │   └── DTOs/
│       ├── Migrations/
│       ├── wwwroot/
│       ├── Program.cs
│       └── comandaAPI.csproj
│
├── tests/
│   └── comandaAPI.Tests/                # Projeto de testes
│       ├── IntegrationTests/            # API completa, com a Groq simulada
│       ├── PrintingTests/               # Texto da comanda gerado por wwwroot/impressao.js
│       ├── ServicesTests/
│       │   └── ComandaServiceTests.cs
│       └── comandaAPI.Tests.csproj
│
├── docs/                                # Documentação
├── comandaAPI.slnx                      # Solution
├── LICENSE
└── README.md
```

## Responsabilidades

**Controllers**

Responsáveis pela camada HTTP e entrada das requisições.

**Services**

Concentram regras e casos de uso da aplicação.

Por exemplo, `ComandaService` encapsula a integração com a Groq, deixando o `ComandaController` responsável por receber a requisição e delegar o processamento.

**Repositories**

Isolam o acesso a dados específicos, como a persistência e rotação dos Refresh Tokens.

**Infrastructure**

Contém Entity Framework Core, Identity, contexto do banco, entidades, inicialização de dados e configurações.

**Middleware**

Centraliza o tratamento de exceções e padroniza as respostas de erro da API.

## Persistência

O projeto utiliza **SQLite + Entity Framework Core**.

O banco armazena:

- Usuários e roles através do ASP.NET Core Identity
- Refresh Tokens
- Relacionamentos entre usuários e tokens

As alterações de estrutura são controladas através de **EF Core Migrations**.
