# iFood

## O que faz

A integração publica o cardápio do ISM no catálogo de um merchant do iFood. O sentido da sincronização é **ISM → iFood**: categorias ativas, nome e descrição dos pratos ativos e preço cadastrado no ISM. Ela não importa vendas, pedidos, tendências ou dados de mercado do iFood.

## Configuração e uso

1. Abra **Integrações → iFood**.
2. Informe Client ID, Client Secret e Merchant ID fornecidos para a API do iFood e salve.
3. Use **Validar acesso ao iFood**. O ISM obtém um token e testa o acesso ao catálogo.
4. Ative o botão iFood. A API exige uma validação bem-sucedida antes de gravar o estado ativo.
5. Use **Sincronizar cardápio**. O resultado mostra quantas categorias e pratos foram tratados.

O segredo não é exibido novamente depois de salvo. O Client ID aparece parcialmente e o Merchant ID é mostrado para ajudar a reconhecer a configuração.

## Fluxo

```text
Gerente configura credenciais
           |
           v
ISM guarda segredo e Merchant ID
           |
           +---- validar ----> OAuth iFood ----> acesso ao catálogo
           |                                      |
           |                              sucesso para ativar
           v
Botão ativo -> ler categorias/pratos do ISM -> localizar/criar/atualizar no iFood
                                                    |
                                                    v
                                         salvar IDs do iFood no ISM
```

Para evitar duplicações, a sincronização reaproveita os IDs externos já associados; também procura por código externo e nome dentro da categoria. Se encontra nomes duplicados no iFood, interrompe e pede que a duplicidade seja resolvida. Os IDs externos ficam associados às categorias e pratos locais.

## Como conferir

- O status do catálogo informa itens ativos no ISM e quantos têm associação iFood salva.
- A sincronização pode ser repetida: itens associados são atualizados, não enviados indiscriminadamente como novos.
- Com a integração desativada, a API rejeita a sincronização.

## Limites atuais

- Não baixa pedidos nem informações de vendas.
- Os gráficos “Tendências iFood na região” da dashboard são ilustrativos, com referência visual ao Centro de São Paulo. Não vêm da API do iFood nem representam tendências reais.
- A API do iFood precisa autorizar o Client ID/Secret e o Merchant ID precisa ter acesso ao catálogo. Mudanças de contrato ou permissões do iFood podem exigir atualização do conector.
