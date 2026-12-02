# Instalação e configuração local

Este guia sobe o ISM em ambiente de desenvolvimento. Para instruções resumidas, veja o [README](../../README.md).

## Requisitos

- Docker Engine e Docker Compose v2.
- Git.
- Para executar sem Docker: .NET 8 SDK, Node.js 22, npm e MySQL 8.4.

## Docker Compose

Na raiz do repositório:

```bash
cp .env.example .env
./scripts/sync-branch-db.sh
```

Revise as portas e credenciais do banco no `.env`. Para habilitar o seed de demonstração, configure:

```dotenv
SEED_DEMO_DATA=true
SEED_PASSWORD=uma-senha-local-forte
```

Em seguida, inicie os serviços:

```bash
docker compose up --build -d
docker compose logs -f backend frontend
```

- Frontend: `http://localhost:3000`
- API: `http://localhost:8080`
- Swagger: `http://localhost:8080/swagger`

O backend aguarda o MySQL e aplica migrations na inicialização. O seed é idempotente, só executa em `Development` e cria os perfis Administrador, Gerente, Chef, Garçom e Caixa. Se `SEED_PASSWORD` ficar vazio, o valor local de fallback do código é `admin123`; prefira sempre informar sua própria senha. As credenciais de e-mail estão listadas em [Perfis e autorização](../security/perfis-e-autorizacao.md).

Encerre sem remover o volume do banco:

```bash
docker compose down
```

Para atualizar migrations explicitamente:

```bash
docker compose --profile tools run --rm db-migrate
```

`db-reset` apaga e recria o banco da branch selecionada. Execute somente quando aceitar perder os dados locais:

```bash
docker compose --profile tools run --rm db-reset
```

## Variáveis de ambiente

O arquivo `.env.example` lista os valores reconhecidos pelo Compose. As variáveis principais são:

| Grupo | Variáveis | Finalidade |
| --- | --- | --- |
| Banco e portas | `MYSQL_*`, `MYSQL_PORT`, `BACKEND_PORT`, `FRONTEND_PORT` | Banco local e portas publicadas. |
| Autenticação | `JWT_SECRET_KEY` | Segredo para assinatura dos JWT. O valor de exemplo é local; gere um segredo único por ambiente compartilhado/produtivo. |
| Frontend e CORS | `NUXT_API_BASE`, `NUXT_PUBLIC_API_BASE`, `CORS_ALLOWED_ORIGINS` | Endereços do backend vistos pelo Nuxt e navegador e origens autorizadas pela API. |
| Seed | `SEED_DEMO_DATA`, `SEED_PASSWORD` | Ativa os dados demonstrativos e define a senha das contas locais. |
| Assistente | `ASSISTANT_AI_ENABLED`, `ASSISTANT_AI_MODEL`, `ASSISTANT_OLLAMA_BASE_URL`, `ASSISTANT_AI_TIMEOUT_SECONDS` | Provedor Ollama padrão opcional para as conversas. |
| Importação visual | `PHOTO_IMPORT_API_ENDPOINT`, `PHOTO_IMPORT_MODEL`, `PHOTO_IMPORT_APIKEY` | Provedor global opcional para importar dados de imagens. |
| E-mail | `SMTP_ENABLED`, `SMTP_HOST`, `SMTP_PORT`, `SMTP_SECURITY`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_FROM_ADDRESS`, `SMTP_FROM_NAME` | Envio de notificações por SMTP. |
| WhatsApp | `WHATSAPP_ENABLED`, `WHATSAPP_BASE_URL`, `WHATSAPP_API_KEY`, `WHATSAPP_SESSION` | Gateway WAHA opcional. A porta e o dashboard local usam as variáveis `WHATSAPP_PORT` e `WHATSAPP_DASHBOARD_*`. |
| Telegram | `TELEGRAM_ENABLED`, `TELEGRAM_BOT_TOKEN`, `TELEGRAM_BOT_USERNAME`, `TELEGRAM_BOT_ID`, `TELEGRAM_ISM_URL` | Bot opcional; o token é lido apenas pelo backend. |

Não versione `.env` nem chaves reais. As variáveis do assistente e de importação configuram o fallback de servidor; uma configuração específica do restaurante pode prevalecer conforme descrito abaixo.

### Provedores e chaves de IA

Para configurar o assistente/agentes por restaurante:

1. Entre como `Admin` vinculado ao restaurante ou `Manager`.
2. Abra **Configurações → Inteligência Artificial**.
3. Selecione o provedor, informe modelo e chave de API, salve e selecione **Testar conexão**.

Provedores disponíveis: OpenAI, OpenCode Go, Gemini, Anthropic, DeepSeek, OpenRouter, Groq e Mistral. A chave é armazenada no backend e a API de leitura informa somente se existe uma chave configurada; ela não devolve o segredo. O Super Admin também pode ajustar a configuração por restaurante.

Para importar fotos de notas e outros documentos, configure a área de visão computacional em **Configurações → Inteligência Artificial**. A chave armazenada para o restaurante tem precedência sobre `PHOTO_IMPORT_APIKEY`. O endpoint e modelo global vêm de `PHOTO_IMPORT_API_ENDPOINT` e `PHOTO_IMPORT_MODEL`. Ollama não requer chave, mas o backend precisa alcançar o serviço e o modelo escolhido deve estar instalado.

### Integrações externas

- **iFood:** configure as credenciais de catálogo em **Integrações → iFood** e teste antes de ativar. A disponibilidade exige credenciais válidas.
- **Telegram:** crie o bot no BotFather e defina `TELEGRAM_BOT_TOKEN`, `TELEGRAM_BOT_USERNAME` e `TELEGRAM_BOT_ID` no ambiente do backend; depois faça o vínculo individual pela tela de Integrações. Execute somente um poller por bot.
- **E-mail:** habilite SMTP e informe servidor, porta, segurança, usuário, senha e remetente.
- **WhatsApp:** requer o gateway WAHA e credenciais próprias; mantenha o serviço desabilitado até concluir sua instalação e configuração.

Passos completos: [Integrações](../integracoes/README.md), [Telegram](../integracoes/telegram.md) e [Notificações](notifications.md).

## Execução sem Docker

1. Inicie um MySQL 8.4 e configure `ConnectionStrings:DefaultConnection` em `backend/src/ISM.API/appsettings.Development.json`.
2. Inicie o backend; migrations são aplicadas pelo host em `Development`.
3. Em outro terminal, configure o endereço público da API para o navegador e inicie o Nuxt.

```bash
dotnet run --project backend/src/ISM.API/ISM.API.csproj
npm --prefix frontend ci
npm run --prefix frontend dev
```

O Nuxt usa `NUXT_API_BASE` para chamadas do servidor e `NUXT_PUBLIC_API_BASE` para chamadas do navegador. A API também precisa autorizar a origem do frontend em `Cors:AllowedOrigins`.

## Git hooks locais

O repositório inclui `pre-commit` para detectar marcadores de conflito e alterações em migrations existentes, e `post-checkout` para selecionar o volume local do banco da branch. Para habilitar:

```bash
git config core.hooksPath .githooks
```

O `post-checkout` chama `scripts/sync-branch-db.sh`, que cria o `.env` a partir do exemplo caso ainda não exista e atualiza apenas `ISM_BRANCH_SLUG`. Para remover a integração local de hooks, use `git config --unset core.hooksPath`.
