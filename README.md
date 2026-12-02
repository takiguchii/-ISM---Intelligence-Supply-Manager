# ISM — Intelligence Supply Manager

Plataforma de gestão para restaurantes que reúne estoque, compras, cardápio, custos, pedidos, financeiro e integrações em um único sistema. O ISM combina regras de negócio auditáveis com assistentes que consultam dados autorizados do restaurante.

## Visão do produto

<p align="center">
  <img src="docs/image/DashboardInicial.png" alt="Dashboard do ISM" width="100%">
</p>

| Cardápio | Assistente e agentes |
| --- | --- |
| ![Cardápio do ISM](docs/image/Cardapio.png) | ![Chat com os agentes do ISM](docs/image/ChatAgents.png) |

| Indicadores do restaurante | Métricas operacionais |
| --- | --- |
| ![Indicadores do restaurante](docs/image/MetricaDashboard1.png) | ![Métricas operacionais](docs/image/MetricaDashboard2.png) |

![Integrações disponíveis](docs/image/Integrações.png)

O sistema oferece gestão de insumos e fornecedores, ficha técnica e análise de CMV, importação de dados, comandas entre salão/cozinha/caixa, financeiro e alertas operacionais. Os agentes de estoque, precificação, fornecedores e financeiro trabalham com dados do tenant autenticado; consultas conversacionais não executam compras nem alteram dados por texto livre.

## Tecnologias

- **Backend:** .NET 8, ASP.NET Core, Entity Framework Core e MySQL 8.4.
- **Frontend:** Nuxt 3, Vue 3, TypeScript, Pinia, Tailwind CSS e Element Plus.
- **Execução local:** Docker Compose; também é possível executar frontend e backend separadamente.

## Começar com Docker

### Requisitos

- Git.
- Docker Engine e Docker Compose v2.

### Instalação

```bash
git clone <URL_DO_REPOSITORIO>
cd ISM-Intelligence-Supply-Manager
cp .env.example .env
./scripts/sync-branch-db.sh
```

Edite o `.env` antes de iniciar. Para criar dados de demonstração, habilite o seed e defina uma senha local:

```dotenv
SEED_DEMO_DATA=true
SEED_PASSWORD=uma-senha-local-forte
```

Inicie a aplicação:

```bash
docker compose up --build -d
docker compose logs -f backend frontend
```

Abra [http://localhost:3000](http://localhost:3000). A API e o Swagger ficam em [http://localhost:8080](http://localhost:8080) e [http://localhost:8080/swagger](http://localhost:8080/swagger).

Para encerrar os containers sem apagar os dados do banco:

```bash
docker compose down
```

O Compose e o backend aplicam as migrations durante a inicialização. Operações de banco também estão disponíveis no perfil `tools`:

```bash
docker compose --profile tools run --rm db-migrate
```

`db-reset` recria o banco da branch atual e apaga os dados locais; use somente quando essa perda for intencional:

```bash
docker compose --profile tools run --rm db-reset
```

## Acesso de demonstração

Com `SEED_DEMO_DATA=true`, o backend cria cinco usuários locais. Todos usam o valor de `SEED_PASSWORD`:

| Perfil | E-mail |
| --- | --- |
| Administrador | `admin@ism.com.br` |
| Gerente | `gerente@ism.com.br` |
| Chef / Cozinha | `chef@ism.com.br` |
| Garçom / Atendimento | `garcom@ism.com.br` |
| Caixa | `caixa@ism.com.br` |

O seed só é executado em ambiente `Development`. Em desenvolvimento, se `SEED_PASSWORD` estiver vazio, o código usa `admin123`; configure uma senha própria antes de iniciar e nunca reutilize a senha padrão em ambiente compartilhado. O login é feito pela tela inicial em `/login`.

Veja a [matriz de perfis e permissões](docs/security/perfis-e-autorizacao.md) para as responsabilidades e rotas de cada cargo.

## Configuração

`.env.example` documenta as variáveis consumidas pelo Docker Compose. As principais são:

| Variável | Uso |
| --- | --- |
| `MYSQL_DATABASE`, `MYSQL_USER`, `MYSQL_PASSWORD`, `MYSQL_ROOT_PASSWORD` | Banco local MySQL. Troque os valores de exemplo antes de compartilhar o ambiente. |
| `JWT_SECRET_KEY` | Segredo para assinatura dos tokens. O valor de exemplo é local; gere um segredo próprio por ambiente compartilhado/produtivo. |
| `BACKEND_PORT`, `FRONTEND_PORT`, `MYSQL_PORT` | Portas publicadas na máquina. |
| `NUXT_API_BASE`, `NUXT_PUBLIC_API_BASE`, `CORS_ALLOWED_ORIGINS` | Comunicação entre frontend, navegador e API. |
| `SEED_DEMO_DATA`, `SEED_PASSWORD` | Dados e contas locais de demonstração. |
| `ASSISTANT_AI_ENABLED`, `ASSISTANT_AI_MODEL`, `ASSISTANT_OLLAMA_BASE_URL` | Provedor Ollama global opcional para o assistente. |
| `PHOTO_IMPORT_API_ENDPOINT`, `PHOTO_IMPORT_MODEL`, `PHOTO_IMPORT_APIKEY` | Provedor global opcional para extração de dados de imagens. |
| `SMTP_*`, `WHATSAPP_*`, `TELEGRAM_*` | Canais de notificação externos, desativados por padrão. |

### Cadastrar uma API de IA

Para configurar o assistente e os agentes, entre como administrador ou gerente e abra **Configurações → Inteligência Artificial**. Escolha o provedor, informe modelo e chave, salve e use **Testar conexão**. O ISM aceita OpenAI, OpenCode Go, Gemini, Anthropic, DeepSeek, OpenRouter, Groq e Mistral. A chave fica associada ao restaurante e não é devolvida ao frontend.

Para usar um provedor local Ollama como padrão do servidor, defina `ASSISTANT_AI_ENABLED=true`, `ASSISTANT_AI_MODEL` e `ASSISTANT_OLLAMA_BASE_URL`. O serviço Ollama precisa estar acessível pelo backend; no Docker Desktop/Linux, o endereço `host.docker.internal` é preparado pelo Compose.

Para importar notas ou outros documentos por imagem, configure o provedor na área de visão computacional em **Configurações → Inteligência Artificial**. Uma configuração salva para o restaurante tem precedência sobre o fallback do servidor. O fallback usa `PHOTO_IMPORT_API_ENDPOINT`, `PHOTO_IMPORT_MODEL` e `PHOTO_IMPORT_APIKEY`; mantenha a chave somente no `.env` ou no gerenciador de segredos.

As integrações iFood e Telegram são configuradas nas áreas **Integrações** e **Configurações** da aplicação. SMTP, WhatsApp/WAHA e Telegram exigem credenciais de servidor em variáveis `SMTP_*`, `WHATSAPP_*` e `TELEGRAM_*`; mantenha-as fora do Git. Consulte [integrações](docs/integracoes/README.md) e [notificações](docs/development/notifications.md) para os passos de cada serviço.

## Executar sem Docker

Para o frontend, use Node.js 22 e uma API acessível. Para o backend, use .NET 8 SDK e MySQL 8.4.

```bash
# Terminal 1: backend (configure a connection string em appsettings.Development.json)
dotnet run --project backend/src/ISM.API/ISM.API.csproj

# Terminal 2: frontend
npm --prefix frontend ci
npm run --prefix frontend dev
```

O frontend usa `NUXT_API_BASE` no servidor Nuxt e `NUXT_PUBLIC_API_BASE` no navegador. Ajuste essas variáveis e a origem correspondente em `Cors:AllowedOrigins` se a API não estiver em `http://localhost:8080`.

## Perfis e agentes

O ISM tem cinco perfis: `Admin`, `Manager`, `Chef`, `Waiter` e `Cashier`. Administradores e gerentes administram as áreas de gestão; chef, garçom e caixa recebem telas operacionais próprias, com permissões aplicadas também no backend. Consulte [Perfis e autorização](docs/security/perfis-e-autorizacao.md).

O assistente geral coordena consultas de estoque, precificação, fornecedores e financeiro. Os detalhes de cada agente, ferramentas disponíveis e limites estão em [Agentes](docs/agentes/README.md). A API de conversação exige usuário autenticado com papel gerencial e restaurante associado.

## Desenvolvimento e validação

```bash
# Backend
dotnet build backend/src/ISM.API/ISM.API.csproj
dotnet test backend/ISM.sln

# Frontend
npm run --prefix frontend build
```

## Documentação

- [Índice da documentação](docs/README.md)
- [Instalação e configuração local](docs/development/setup.md)
- [API e Swagger](docs/api/README.md)
- [Arquitetura do backend](docs/architecture/backend.md)
- [Integrações](docs/integracoes/README.md)
- [Desenvolvimento e contribuição](CONTRIBUTING.md)

## Estrutura do repositório

```text
backend/       API .NET, camadas de aplicação/domínio/infraestrutura e testes
frontend/      Aplicação Nuxt 3, componentes, páginas e serviços
database/      Inicialização, scripts e seeds MySQL
docs/          Guias de produto, arquitetura, operação e segurança
docker/        Imagens de desenvolvimento dos serviços
```
