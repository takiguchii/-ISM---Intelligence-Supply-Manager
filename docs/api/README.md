# API do ISM

O backend é uma API REST em ASP.NET Core (.NET 8). Em desenvolvimento, a especificação interativa fica em `http://localhost:8080/swagger`. O Swagger/OpenAPI gerado pelo backend é a referência completa de rotas e contratos.

As rotas protegidas exigem JWT obtido por `POST /api/auth/login`. O backend aplica autorização por perfil e restaurante; o `restaurantId` do tenant vem da identidade autenticada, não de um valor escolhido pelo cliente.

## Principais grupos

| Grupo | Rotas | Finalidade |
| --- | --- | --- |
| Autenticação | `/api/auth/*` | Login, registro, sessão, troca de senha e autenticação de dois fatores. |
| Dashboard | `/api/dashboard/metrics` | Indicadores do restaurante para `Admin` e `Manager`. |
| Estoque | `/api/stock/products/*` | Produtos, consulta paginada e manutenção administrativa. |
| Fornecedores | `/api/suppliers/*` | Cadastro e histórico de fornecedores. |
| Cardápio | `/api/menu/categories/*`, `/api/menu/dishes/*` | Categorias, pratos, fichas e custos. |
| Pedidos e comandas | `/api/orders/*` | Pedidos, filas operacionais, comandas e pagamentos registrados. |
| Financeiro | `/api/finance/*` | Lançamentos e resumo financeiro administrativo. |
| Importações | `/api/import/*` | Prévia, importação de arquivos/imagens, confirmação de recibos e histórico. |
| Assistente e agentes | `/api/assistant/*` | Conversas, threads, ferramentas, alertas contextuais e automações. |
| Alertas | `/api/system/alerts/*` | Consulta, leitura e descarte de alertas. |
| Restaurante | `/api/me/restaurant/*`, `/api/restaurants/{id}/*` | Perfil, integração, assinatura e configuração de provedores. |
| Equipe | `/api/users/*` | Usuários e permissões da equipe. |
| Notificações e Telegram | `/api/me/notifications/*`, `/api/me/telegram/*`, `/api/notifications/whatsapp/*` | Preferências, prévias, histórico, testes e vínculo de Telegram. |
| Sistema | `/api/system/status` | Estado da API e conectividade. |

As áreas operacionais de garçom, cozinha e caixa usam os contratos de pedidos e comandas, mas têm permissões distintas. Consulte [Perfis e autorização](../security/perfis-e-autorizacao.md) e [Fluxo de comandas](../development/fluxo-comandas.md).

## Configuração de provedores

As credenciais de IA por restaurante são configuradas por `Admin` do restaurante ou `Manager`:

- `GET/PUT /api/me/restaurant/agent-config` e `POST /api/me/restaurant/agent-config/test`: assistente e agentes.
- `GET/PUT /api/me/restaurant/ai-config` e `POST /api/me/restaurant/ai-config/test`: extração por imagem.
- As rotas equivalentes `/api/restaurants/{restaurantId}/agent-config` e `/ai-config` são restritas ao Super Admin da plataforma.

A resposta de configuração não revela a chave salva. A API de importação e o estado dos agentes são explicados em [Instalação e configuração](../development/setup.md).

## Autenticação e exemplos

1. Envie e-mail e senha para `POST /api/auth/login`.
2. Use o access token retornado como `Authorization: Bearer <token>` nas rotas protegidas.
3. Consulte `GET /api/auth/me` para verificar usuário, papel e restaurante da sessão.

Exemplo de chamada:

```bash
curl http://localhost:8080/api/system/status
```

Para chamadas autenticadas, acrescente o cabeçalho `Authorization`. As credenciais de seed são apenas para ambiente local; veja a [matriz de perfis](../security/perfis-e-autorizacao.md).
