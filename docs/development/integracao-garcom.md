# Atendimento do garçom

O perfil `Waiter` trabalha no salão pelas rotas `/garcom` e `/atendimento`. A interface consulta o cardápio do restaurante autenticado, permite montar pedidos com mesa, itens, quantidades e observações e envia o pedido ao backend.

## Fluxo de atendimento

1. O gerente ou administrador cadastra o colaborador com perfil **Garçom / Atendimento** e o associa ao restaurante.
2. O garçom entra com sua conta e escolhe itens disponíveis no cardápio.
3. Ao enviar, o pedido é persistido e encaminhado à fila da cozinha do mesmo restaurante.
4. A cozinha atualiza o preparo. Quando o pedido fica pronto, o garçom confirma a entrega.
5. A comanda permanece disponível para consulta e pagamento no caixa, conforme o [fluxo de comandas](fluxo-comandas.md).

O rascunho do carrinho é temporário e não sobrevive a um recarregamento completo. Pedidos enviados são persistidos no backend e continuam visíveis após recarregar a página.

## Acesso e limites

- `Waiter` pode consultar o cardápio e criar/acompanhar pedidos do próprio restaurante.
- A API valida o estado do pedido antes de aceitar cada transição e impede acessar dados de outro restaurante.
- O garçom não edita cadastros administrativos, não opera a tela de caixa e não altera os estados reservados à cozinha.
- Caixa, cozinha e atendimento são protegidos por perfil no middleware do frontend e pelas policies do backend.

Para a matriz completa de permissões, consulte [Perfis e autorização](../security/perfis-e-autorizacao.md). Os endpoints de pedidos estão no [Swagger da API](../api/README.md).
