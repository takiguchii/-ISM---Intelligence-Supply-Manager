# Docker Compose

O `docker-compose.yml` sobe MySQL 8.4, backend .NET 8 e frontend Nuxt 3 na rede interna `ism-network`.

## Serviços e persistência

- **mysql:** banco MySQL; o volume `mysql_data` preserva dados locais e recebe um nome baseado em `ISM_BRANCH_SLUG`.
- **backend:** API ASP.NET Core, migrations na inicialização, leitura das variáveis do `.env` e bind mount do código para hot reload.
- **frontend:** Nuxt 3 em modo de desenvolvimento, com `npm ci` quando o lockfile muda e bind mount para hot reload.
- **db-migrate / db-reset:** utilitários sob o perfil Compose `tools`.

O backend aguarda o healthcheck do banco. O frontend aguarda o healthcheck do backend. Os volumes de NuGet e `node_modules` aceleram os reinícios e não são removidos por `docker compose down`.

## Seleção do banco por branch

O hook `post-checkout` executa `scripts/sync-branch-db.sh`. Ele atualiza somente `ISM_BRANCH_SLUG` no `.env` local, preservando as demais variáveis, e escolhe um volume MySQL separado por branch. Para executar manualmente:

```bash
./scripts/sync-branch-db.sh
```

Se o `.env` não existir, o script o cria a partir de `.env.example`. Nenhum container ou volume é removido automaticamente ao trocar de branch.

## Migrations e reset

Para aplicar migrations sem iniciar o backend da aplicação:

```bash
docker compose --profile tools run --rm db-migrate
```

Para apagar e criar novamente o banco da branch selecionada:

```bash
docker compose --profile tools run --rm db-reset
```

O reset apaga os dados daquele volume MySQL. Confira `ISM_BRANCH_SLUG` antes de executá-lo.

## Seed local

Para criar dados demonstrativos, defina `SEED_DEMO_DATA=true` e `SEED_PASSWORD` no `.env`. O seed só roda em `Development`, é idempotente e cria cinco perfis: Administrador, Gerente, Chef, Garçom e Caixa. Ele também inclui dados de demonstração de estoque, compras, cardápio, pedidos e financeiro. Dados de histórico e preço seed são ilustrativos, não cotações atuais.

Consulte [Instalação e configuração](setup.md) para os valores de ambiente e [Perfis e autorização](../security/perfis-e-autorizacao.md) para as contas locais.
