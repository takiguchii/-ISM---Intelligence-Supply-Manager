# Fluxo de pedidos e comandas

O ISM conecta atendimento, cozinha e caixa pela API do restaurante. O garçom envia os pedidos, a cozinha atualiza o preparo e o caixa recebe a comanda. Todas as etapas operacionais usam o tenant autenticado.

## Jornada

1. O garçom cria um ou mais pedidos associados à mesa/comanda.
2. A cozinha recebe os pedidos em `Submitted`, altera para `Preparing` e depois `Ready`.
3. O garçom confirma a entrega, alterando o pedido pronto para `Completed`.
4. O Caixa consulta as comandas abertas e recebe os pedidos concluídos. Uma comanda pode reunir várias rodadas da mesma mesa.
5. O backend registra o pagamento e marca a comanda e seus pedidos como pagos. A mesa pode iniciar outra comanda depois do pagamento.

## API de comandas

- `GET /api/orders/tabs/open`: lista comandas abertas; aceita `tableReference` para filtrar por mesa.
- `POST /api/orders/tabs/{tabId}/payments`: registra o recebimento da comanda.
- `POST /api/orders/tabs/{tabId}/reopen`: reabre uma comanda conforme as regras do serviço.

O pagamento exige uma chave de idempotência, forma de pagamento e total válido. O backend confere versão/estado, valor e escopo do restaurante dentro de uma transação. Repetir a mesma operação com a mesma chave não duplica o pagamento; uma alteração concorrente retorna conflito. O total enviado deve corresponder ao valor atual calculado no servidor.

Pagamentos concluídos ficam associados a `PaidTabId`. Pedidos pagos não podem ser editados nem excluídos. A API permite consulta de comandas e pagamento para `Cashier`, `Manager` e `Admin` dentro do escopo autorizado. A tela `/caixa` permanece exclusiva do perfil `Cashier`.

## Operação do caixa

A fila exibe uma entrada por comanda, com todas as rodadas e total agregado. O caixa pode dividir o recebimento entre formas de pagamento e calcular troco quando houver dinheiro. Depois que o backend confirma o pagamento, o frontend grava o comprovante e os detalhes do turno localmente no navegador. Turnos, movimentações e comprovantes não são compartilhados entre dispositivos.

Se outra sessão alterar a comanda durante o recebimento, o backend recusa a operação com conflito. Atualize a fila e confira os dados antes de tentar novamente. O histórico de pedidos e os indicadores do restaurante usam o pagamento registrado no servidor.

## Permissões operacionais

| Papel | Criar pedido | Atualizar preparo | Confirmar entrega | Receber comanda |
| --- | --- | --- | --- | --- |
| `Waiter` | Sim | Não | Pedido `Ready` | Não |
| `Chef` | Não | `Submitted` → `Preparing` → `Ready` | Não | Não |
| `Cashier` | Não | Não | Não | Sim |
| `Manager` / `Admin` do restaurante | Gestão administrativa | Conforme endpoints administrativos | Conforme endpoints administrativos | Sim pela API; não acessa a tela `/caixa` |

As policies do backend são a autoridade final. Consulte [Perfis e autorização](../security/perfis-e-autorizacao.md) e os contratos atuais no [Swagger](../api/README.md).

## Código relacionado

- `backend/src/ISM.API/Controllers/Orders/OrdersController.cs`
- `backend/src/ISM.Application/Services/Orders/`
- `frontend/pages/garcom.vue`, `frontend/pages/chef.vue` e `frontend/pages/caixa.vue`
- `frontend/services/modules/orders/tabService.ts`
