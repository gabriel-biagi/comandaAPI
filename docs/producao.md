# Produção

[← Voltar ao README](../README.md)

## Variáveis de ambiente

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

## Publicar

Publique a API e gere o executável que aplica as migrations, a partir de `src/comandaAPI`:

```bash
dotnet publish -c Release -o publish
dotnet ef migrations bundle -o publish/efbundle.exe
```

No Linux, use `publish/efbundle` como nome do executável.

## Banco de dados

Mantenha o banco **fora da pasta publicada**, para que uma atualização não o apague. A pasta dele precisa existir e permitir gravação. Use um disco local: o modo de gravação do SQLite (WAL) não funciona em disco de rede.

No servidor, com as variáveis definidas, execute o `efbundle` dentro da pasta publicada **antes** de iniciar a nova versão. Ele cria ou atualiza o banco indicado em `ConnectionStrings__Comanda`. Sem essa variável, ele cria um `comanda.db` na pasta atual, que a API não usa em produção. Inicie a API também a partir da pasta publicada. Se o banco não existir ou estiver desatualizado, ela não inicia.

## HTTPS

A API precisa ser acessada por **HTTPS**: fora do ambiente de desenvolvimento, os cookies de autenticação são enviados apenas em conexões seguras.

## Conferir o limite de login

O limite usa o IP da conexão e ignora o cabeçalho `X-Forwarded-For`, que qualquer pessoa pode falsificar. Se houver um proxy na frente da API, todos os acessos podem chegar com o IP dele e dividir o mesmo limite. Confira depois de publicar:

1. Pelo Wi-Fi, erre o login com um usuário inexistente até aparecer o aviso de muitas tentativas.
2. Pelo 4G, entre normalmente. Se o aviso também aparecer, a API está recebendo o IP do proxy, e é preciso configurar os proxies confiáveis (`ForwardedHeadersOptions.KnownProxies`).

A contagem fica na memória e zera quando a API reinicia.

## Backup

O banco guarda os usuários e as sessões. As comandas não são gravadas. Faça uma cópia antes de cada atualização:

1. Pare a API.
2. Copie o `comanda.db` para outro local. Se existirem `comanda.db-wal` e `comanda.db-shm` na mesma pasta, copie-os junto: eles podem conter dados ainda não gravados no arquivo principal.
3. Execute o `efbundle` e inicie a nova versão.

Para restaurar, pare a API, apague os arquivos `comanda.db*` atuais e coloque os da cópia no lugar. Guarde a cópia em local protegido, porque ela contém os usuários e os hashes das senhas.
