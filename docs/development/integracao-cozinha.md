# Operação da cozinha

O perfil `Chef` trabalha nas rotas `/chef` e `/cozinha`. A fila recebe pedidos enviados pelo garçom do mesmo restaurante e mostra mesa, itens, quantidades, observações e horário.

## Preparar pedidos

1. Em **Recebidos**, localize o pedido e selecione **Iniciar preparo** (`Submitted` → `Preparing`).
2. Ao finalizar, selecione **Despachar para o salão** (`Preparing` → `Ready`).
3. O garçom confirma a entrega, mudando o pedido para `Completed`; o pedido deixa a fila ativa da cozinha.

A fila atualiza periodicamente enquanto a aba está visível e pode ser atualizada manualmente. A tela **Pedidos** permite consultar outros estados e buscar por mesa, número, prato ou observação. A seção **Cardápio** consulta pratos e disponibilidade, sem permitir edição do cadastro.

## Permissões

O Chef pode atualizar apenas as etapas de preparo. Não pode criar pedidos, confirmar entregas, receber pagamentos, cancelar pedidos, gerenciar equipe ou acessar financeiro e áreas administrativas de estoque. A API valida as transições, versão do pedido e restaurante, mesmo que a chamada venha fora da interface.

## Componentes relacionados

- `frontend/components/kitchen/KitchenPanel.vue`: fila e atualização.
- `frontend/components/kitchen/KitchenOrderCard.vue`: ações por pedido.
- `frontend/components/kitchen/KitchenHistory.vue`: consulta dos demais estados.
- `frontend/services/modules/orders/`: operações de pedidos.
- [Fluxo de pedidos e comandas](fluxo-comandas.md).
