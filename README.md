# ComandaAPI

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square)
![License](https://img.shields.io/badge/license-MIT-green?style=flat-square)
![Status](https://img.shields.io/badge/status-MVP%20funcional-brightgreen?style=flat-square)
![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Linux-blue?style=flat-square)

API para transformar mensagens desestruturadas de pedidos em comandas organizadas, utilizando **IA para extração de dados**, autenticação segura e integração com **impressoras térmicas Bluetooth**.

O projeto nasceu de uma necessidade real em uma açaiteria: reduzir o trabalho manual de interpretar pedidos recebidos pelo WhatsApp, revisar as informações e preparar a comanda para impressão.

> **MVP funcional e validado em ambiente real**, incluindo processamento, revisão e impressão térmica.

**Open-source • MIT License**

---

## 📑 Índice

- [⚙️ Como funciona](#como-funciona)
- [✨ Funcionalidades](#funcionalidades)
- [🛠️ Stack](#stack)
- [🏗️ Arquitetura](#arquitetura)
- [🤖 Processamento com IA](#processamento-com-ia)
- [🔐 Autenticação](#autenticação)
- [⚠️ Tratamento de exceções](#tratamento-de-exceções)
- [💾 Persistência](#persistência)
- [🖨️ Impressão térmica](#impressão-térmica)
- [🌐 Endpoints principais](#endpoints-principais)
- [▶️ Executando o projeto](#executando-o-projeto)
- [📊 Status](#status)
- [📜 Licença](#licença)

---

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
ESC/POS
        ↓
RawBT → Impressora Bluetooth
```

A IA atua como **extratora de informações**. O resultado passa por uma etapa de revisão antes da impressão, permitindo que o operador corrija ou complemente os dados.

---

## Funcionalidades

- Processamento de mensagens de pedidos com IA
- Extração de cliente, pedidos, tamanhos, acompanhamentos, valor, pagamento e endereço
- Resposta estruturada em JSON
- Revisão e edição da comanda antes da impressão
- Adição e remoção de pedidos e acompanhamentos
- Preenchimento manual da comanda quando a IA falha ou não encontra o pedido
- Aviso de dados não informados antes de imprimir, com confirmação
- Geração de comandas em **ESC/POS com linhas de 32 colunas**
- Impressão Bluetooth através do **RawBT**, com opção de imprimir novamente
- Interface responsiva para desktop e dispositivos móveis
- Autenticação e autorização com **ASP.NET Core Identity + JWT**
- Access Token e Refresh Token em **cookies HttpOnly**
- Renovação automática e rotação de Refresh Tokens
- Persistência de Refresh Tokens com Entity Framework Core
- Bootstrap automático do usuário `Admin` e das roles `Admin` e `Employee`
- Tratamento global de exceções
- Tratamento específico para falhas de serviços externos
- Logs estruturados para investigação de erros da Groq
- Swagger/OpenAPI para documentação da API

---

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
- Visual Studio

---

## Arquitetura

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
├── comandaAPI.slnx                      # Solution
├── LICENSE
└── README.md
```

### Responsabilidades

**Controllers**

Responsáveis pela camada HTTP e entrada das requisições.

**Services**

Concentram regras e casos de uso da aplicação.

Por exemplo, `ComandaService` encapsula a integração com a Groq, deixando o `ComandaController` responsável por receber a requisição e delegar o processamento.

**Repositories**

Isolam o acesso a dados específicos, como a persistência e rotação dos Refresh Tokens.

**Infrastructure**

Contém Entity Framework Core, Identity, contexto do banco, entidades e inicialização de dados.

**Middleware**

Centraliza o tratamento de exceções e padroniza as respostas de erro da API.

---

## Processamento com IA

O endpoint de comandas recebe o texto original:

```json
{
  "text": "Gabriel, quero um açaí 500ml com paçoca e leite ninho. R$ 25 no Pix..."
}
```

O texto pode ter até **4.000 caracteres**. Acima disso, a interface e a API recusam a mensagem sem truncar, e o texto continua na tela.

O `ComandaService` envia o conteúdo para a Groq utilizando um prompt estruturado e transforma a resposta em um `ComandaResponse`. O formato é exigido com [Structured Outputs](https://console.groq.com/docs/structured-outputs) em modo estrito: ao mudar `ComandaResponse`, atualize também o esquema em `ComandaService`.

Exemplo:

```json
{
  "nome": "Gabriel",
  "pedidos": [
    {
      "item": "Açaí",
      "tamanho": "500ml",
      "acompanhamentos": [
        "Paçoca",
        "Leite Ninho"
      ]
    }
  ],
  "valor": "25,00",
  "formaDePagamento": "Pix",
  "endereço": "Não Informado"
}
```

O resultado não é enviado diretamente para impressão. O frontend apresenta os dados para **revisão e edição**, permitindo que o operador corrija ou complemente as informações antes da geração da comanda.

---

## Autenticação

A API utiliza **ASP.NET Core Identity + JWT + Refresh Token**.

### Fluxo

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

- Access Token: **15 minutos**
- Refresh Token: **7 dias**
- Tokens armazenados em cookies `HttpOnly`
- Refresh Tokens persistidos no SQLite apenas como hash SHA-256
- Rotação do Refresh Token após utilização
- Conta bloqueada por **5 minutos** após **5 senhas erradas**; sessões já abertas continuam funcionando
- Até **10 tentativas de login em 15 minutos por IP**, certas ou erradas. Aparelhos no mesmo Wi-Fi contam juntos. Acima disso, a API responde **429** e registra o IP no log; sessões já abertas continuam funcionando
- Logout e troca de senha encerram as sessões do usuário em **todos os aparelhos**
- Roles através do ASP.NET Core Identity
- Endpoints protegidos com `[Authorize]`

O usuário `Admin` inicial e as roles `Admin` e `Employee` são criados através do **Identity Seeder**, evitando depender de credenciais fixas no código. Usuários cadastrados por `/api/auth/register` recebem a role `Employee`.

> Ao encerrar as sessões, um Access Token já emitido para outro aparelho ainda vale até expirar, em no máximo 15 minutos. Depois disso, é preciso entrar novamente.

---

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

### Falhas da Groq

A API retorna **502 Bad Gateway** com uma mensagem própria para cada situação, e o frontend a mostra ao operador:

| Situação | Nova tentativa | O que o operador vê |
|---|---|---|
| Limite de uso atingido | Não | Quanto tempo esperar |
| Chave inválida | Não | Avisar o administrador |
| Groq fora do ar | Uma | IA indisponível no momento |
| Falha de rede | Uma | Verificar a internet |
| Mais de 15 segundos sem resposta | Uma | A IA demorou demais |
| Resposta fora do formato | Não | A IA não conseguiu interpretar |

O texto do pedido continua na tela, e a comanda pode ser preenchida à mão. O status e a resposta da Groq são registrados no log para investigação.

---

## Persistência

O projeto utiliza **SQLite + Entity Framework Core**.

O banco armazena:

- Usuários e roles através do ASP.NET Core Identity
- Refresh Tokens
- Relacionamentos entre usuários e tokens

As alterações de estrutura são controladas através de **EF Core Migrations**.

---

## Impressão térmica

Após a revisão, a aplicação gera a comanda no formato **ESC/POS** e utiliza o protocolo do RawBT:

```text
Frontend
   ↓
ESC/POS
   ↓
Base64
   ↓
rawbt:base64,...
   ↓
RawBT
   ↓
Bluetooth
   ↓
Impressora térmica
```

O texto é montado em `wwwroot/impressao.js`, em linhas de **32 colunas** (constante `COLUNAS`):

- Textos longos continuam na linha de baixo, sem cortes
- Acentos e símbolos como `º` viram caracteres simples, e emojis são removidos
- Dados não informados saem em branco, depois de confirmados pelo operador

O RawBT não informa ao navegador se a comanda saiu no papel. Por isso, a interface informa apenas o envio e permite imprimir novamente a última comanda.

**A impressão foi validada fisicamente em ambiente real utilizando RawBT e uma impressora Bluetooth.**

---

## Endpoints principais

### Autenticação

```text
POST /api/auth/login
POST /api/auth/logout
POST /api/auth/refresh
GET  /api/auth/user-logged
POST /api/auth/register
POST /api/auth/change-password
```

### Comandas

```text
POST /api/comanda
```

O endpoint de processamento de comandas exige autenticação.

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

Em produção os User Secrets não são carregados. Defina as variáveis de ambiente:

| Variável | Obrigatória | Descrição |
|---|---|---|
| `GroqApiKey` | Sim | Chave da Groq Cloud API |
| `JWT__SecretKey` | Sim | Chave de assinatura dos tokens, com pelo menos 32 bytes |
| `Admin__Username` | Sim | Usuário administrador inicial |
| `Admin__Password` | Sim | Senha do administrador inicial |
| `ConnectionStrings__Comanda` | Sim | Caminho completo do banco, ex.: `Data Source=C:\comanda\comanda.db` ou `Data Source=/var/lib/comanda/comanda.db` |
| `JWT__ValidIssuer` | Não | Substitui o emissor do `appsettings.json` |
| `JWT__ValidAudience` | Não | Substitui a audiência do `appsettings.json` |
| `LoginRateLimit__MaxAttempts` | Não | Tentativas de login por IP em cada período. Padrão: 10 |
| `LoginRateLimit__WindowInMinutes` | Não | Duração do período, em minutos. Padrão: 15 |

Publique a API e gere o executável que aplica as migrations, a partir de `src/comandaAPI`:

```bash
dotnet publish -c Release -o publish
dotnet ef migrations bundle -o publish/efbundle.exe
```

No Linux, use `publish/efbundle` como nome do executável.

Mantenha o banco **fora da pasta publicada**, para que uma atualização não o apague. A pasta dele precisa existir e permitir gravação. Use um disco local: o modo de gravação do SQLite (WAL) não funciona em disco de rede.

No servidor, com as variáveis definidas, execute o `efbundle` dentro da pasta publicada **antes** de iniciar a nova versão. Ele cria ou atualiza o banco indicado em `ConnectionStrings__Comanda`. Sem essa variável, ele cria um `comanda.db` na pasta atual, que a API não usa em produção. Inicie a API também a partir da pasta publicada. Se o banco não existir ou estiver desatualizado, ela não inicia.

A API precisa ser acessada por **HTTPS**: fora do ambiente de desenvolvimento, os cookies de autenticação são enviados apenas em conexões seguras.

### Conferir o limite de login

O limite usa o IP da conexão e ignora o cabeçalho `X-Forwarded-For`, que qualquer pessoa pode falsificar. Se houver um proxy na frente da API, todos os acessos podem chegar com o IP dele e dividir o mesmo limite. Confira depois de publicar:

1. Pelo Wi-Fi, erre o login com um usuário inexistente até aparecer o aviso de muitas tentativas.
2. Pelo 4G, entre normalmente. Se o aviso também aparecer, a API está recebendo o IP do proxy, e é preciso configurar os proxies confiáveis (`ForwardedHeadersOptions.KnownProxies`).

A contagem fica na memória e zera quando a API reinicia.

### Backup

O banco guarda os usuários e as sessões. As comandas não são gravadas. Faça uma cópia antes de cada atualização:

1. Pare a API.
2. Copie o `comanda.db` para outro local. Se existirem `comanda.db-wal` e `comanda.db-shm` na mesma pasta, copie-os junto: eles podem conter dados ainda não gravados no arquivo principal.
3. Execute o `efbundle` e inicie a nova versão.

Para restaurar, pare a API, apague os arquivos `comanda.db*` atuais e coloque os da cópia no lugar. Guarde a cópia em local protegido, porque ela contém os usuários e os hashes das senhas.

---

## Status

**MVP funcional — validado em ambiente real.**

### Implementado

- [x] Processamento de pedidos com IA
- [x] API REST com ASP.NET Core
- [x] Separação Controller / Service
- [x] Repository para Refresh Tokens
- [x] ASP.NET Core Identity
- [x] JWT + Refresh Token
- [x] Renovação automática de autenticação
- [x] Hash dos Refresh Tokens armazenados
- [x] Bloqueio de conta por tentativas de login
- [x] Limite de tentativas de login por IP
- [x] Encerramento de sessões em todos os aparelhos
- [x] Tratamento global de exceções
- [x] Tratamento de falhas de serviços externos
- [x] Preenchimento manual quando a IA falha
- [x] Limite de tamanho da mensagem
- [x] SQLite + Entity Framework Core
- [x] Caminho do banco configurável, verificado ao iniciar
- [x] Interface web responsiva
- [x] Revisão e edição das comandas
- [x] Geração ESC/POS
- [x] Impressão Bluetooth com RawBT
- [x] Validação em ambiente real

### Próximos passos

- [ ] Painel administrativo, restrito ao `Admin`, para criar usuários e trocar senhas diretamente
- [ ] Logins ativos no painel administrativo, para identificar acessos externos
- [ ] Limpeza dos Refresh Tokens expirados
- [ ] Histórico de comandas
- [ ] Refinamento dos prompts e validação da resposta da IA

---

## Licença

Este projeto está licenciado sob a **MIT License**.

Consulte o arquivo [`LICENSE`](./LICENSE) para obter os termos completos da licença.

---

## Objetivo

O projeto foi desenvolvido para resolver um problema operacional real e, ao mesmo tempo, aplicar conceitos de engenharia de software e desenvolvimento backend, incluindo:

- APIs REST
- Separação de responsabilidades
- Injeção de dependência
- Integração com serviços externos
- Autenticação e autorização
- Persistência de dados
- Tratamento de exceções
- Comunicação assíncrona
- Integração com hardware
- Desenvolvimento e validação em ambiente real
