# Outros cartões de integração

Na tela atual também aparecem 99Food, Cardápio Digital, Stone e Fornecedores. Esses cartões descrevem possibilidades futuras; não há integração funcional pronta para ativar nesses conectores. Seus switches permanecem desabilitados e a API de estado rejeita esses IDs.

```text
Cartão informativo -> sem credenciais/configuração disponível -> sem chamadas externas
```

## Situação

- **99Food:** vendas e entregas ainda não conectadas.
- **Cardápio Digital:** não há sincronização externa implementada.
- **Stone:** recebíveis e taxas ainda não conectados.
- **Fornecedores:** não há importação automatizada de catálogo ou pedidos por integração.

Quando um conector for implementado, será necessário definir autenticação, permissões por restaurante, dados trocados, estado persistido, tratamento de falhas e testes antes de liberar o respectivo switch.
