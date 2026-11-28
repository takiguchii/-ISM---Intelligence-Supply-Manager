# Telegram

## O que faz

Permite conversar com o Assistente Orquestrador do ISM pelo bot do Telegram. A configuração do bot é feita no servidor; cada usuário vincula o próprio ID numérico à conta do ISM. O vínculo é associado ao restaurante do usuário e pode habilitar alertas.

## Como conectar

1. Confirme que o bot Telegram está configurado no servidor.
2. Na tela **Integrações → Telegram**, descubra seu ID numérico usando o bot indicado na própria tela.
3. Salve o ID e use **Testar Conexão**.
4. Envie uma mensagem ao bot para iniciar a conversa.
5. Ative ou desative Telegram no botão do cartão de integração.

## Fluxo

```text
Usuário ISM informa ID numérico
             |
             v
ISM salva vínculo usuário <-> Telegram <-> restaurante
             |
             v
Mensagem no bot -> webhook Telegram -> ISM valida vínculo e estado
                                             |
                             +---------------+--------------+
                             |                              |
                        Assistente                    Alertas do restaurante
```

Com a integração desligada, mensagens vinculadas deixam de ser atendidas e alertas Telegram desse restaurante não são encaminhados. Religar mantém o vínculo salvo. Desligar Telegram não desativa outros canais de alerta do usuário.

## Limites atuais

O bot é configurado pela aplicação e compartilhado; não há um token individual por restaurante na tela. O usuário precisa estar vinculado e o servidor precisa ter as opções do bot configuradas.
