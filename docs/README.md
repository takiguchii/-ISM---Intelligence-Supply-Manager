# Documentação do ISM

Referência funcional, técnica e operacional do sistema implementado. O [README do repositório](../README.md) traz a apresentação do produto e o início rápido.

## Produto e acesso

- [Perfis e autorização](security/perfis-e-autorizacao.md): cinco perfis, permissões, telas e regras de equipe.
- [Agentes e assistente](agentes/README.md): responsabilidades, consultas e limites dos agentes.

## Desenvolvimento e operação

- [Instalação e configuração local](development/setup.md): Docker, `.env`, contas de demonstração e provedores externos.
- [Workflow Docker](development/docker-workflow.md): serviços, volume de banco por branch, seed e utilitários.
- [Comandas e pedidos](development/fluxo-comandas.md): ciclo operacional entre garçom, cozinha e caixa.
- [Integração do garçom](development/integracao-garcom.md): telas, rascunhos e chamadas da API.
- [Integração da cozinha](development/integracao-cozinha.md): fila de produção e mudanças de status.
- [Operação do caixa](development/operacao-caixa.md): turnos e recebimentos locais.
- [Configurações do restaurante](development/settings.md)
- [Notificações](development/notifications.md)
- [Ferramentas do backend](development/backend-tooling.md)
- [Sincronização Git](development/git-sync.md)

## APIs, dados e integrações

- [API e Swagger](api/README.md)
- [Integrações](integracoes/README.md): iFood, Telegram, planilhas e conectores informativos.
- [Corpus de recibos para testes de importação](Imagens%20de%20notas/manifest.json)

## Arquitetura e segurança

- [Arquitetura do backend](architecture/backend.md)
- [Arquitetura da fundação](architecture/foundation.md)
- [Arquitetura dos agentes](agents/architecture.md)
- [Dívidas de segurança da fundação](security/foundation-hardening-debt.md)
- [ADR 0001 — Foundation](decisions/0001-phase-one-foundation.md)

Os documentos descrevem comportamentos verificados no código ou decisões arquiteturais vigentes. Planos de implementação, prompts, checkpoints, logs de execução, roteiros de apresentação e resultados brutos de modelos não fazem parte da documentação operacional do produto.
