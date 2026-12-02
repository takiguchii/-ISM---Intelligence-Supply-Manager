# Operação do caixa

A rota `/caixa` é exclusiva do perfil `Cashier`, sempre vinculado a um restaurante. A fila mostra comandas abertas e os pedidos concluídos que podem ser recebidos. Administradores e gerentes podem usar as rotas de pagamento da API, mas a tela operacional do Caixa continua restrita ao `Cashier`.

## Receber uma comanda

1. Abra a comanda e confira mesa, pedidos, itens e total calculado pelo servidor.
2. Selecione a forma de pagamento e, para dinheiro, informe o valor entregue para calcular o troco.
3. Confirme o recebimento. A tela envia o pagamento para `POST /api/orders/tabs/{tabId}/payments`, com chave de idempotência.
4. Após a confirmação do backend, o pedido é marcado como pago e o ISM guarda um comprovante interno associado ao turno local do navegador.

Se a comanda mudar antes da confirmação, o backend devolve conflito e a fila precisa ser atualizada. A chave de idempotência evita duplicar o pagamento em uma repetição da mesma solicitação.

## Pedidos e turnos

O Caixa pode editar ou remover pedidos ainda não pagos na fila, mas não pode criar pedidos nem alterar status pela rota administrativa de pedidos. Pedidos pagos não podem ser alterados ou removidos. Comandas pagas saem da fila aberta; seus pedidos e pagamentos permanecem no servidor para consulta e contabilização.

Abrir, movimentar e fechar turno, além dos comprovantes detalhados do Caixa, são dados locais do navegador e do restaurante selecionado. Não há sincronização de turnos entre dispositivos. O pagamento da comanda, por sua vez, é persistido pelo backend e sincronizado com o estado do pedido.

## Rotas relacionadas

- `GET /api/orders/tabs/open`: lista as comandas abertas do restaurante.
- `POST /api/orders/tabs/{tabId}/payments`: registra o pagamento idempotente.
- `POST /api/orders/tabs/{tabId}/reopen`: reabre uma comanda quando permitido.
- `GET /api/orders/{id}`: consulta detalhes de um pedido para conferência.

Consulte [Fluxo de pedidos e comandas](fluxo-comandas.md) para as transições de garçom e cozinha e [Perfis e autorização](../security/perfis-e-autorizacao.md) para as permissões.
