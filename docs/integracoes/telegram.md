# Integração com Telegram

O Telegram permite que usuários `Admin` e `Manager` vinculados ao restaurante consultem o ISM pelo assistente e recebam alertas. Cada vínculo é individual; grupos não recebem dados do restaurante.

## Configurar o bot

1. Crie um bot no Telegram usando o BotFather.
2. No ambiente do backend, defina `TELEGRAM_ENABLED=true`, `TELEGRAM_BOT_TOKEN`, `TELEGRAM_BOT_USERNAME` e `TELEGRAM_BOT_ID`.
3. Recrie o backend para aplicar as variáveis. Mantenha o token apenas em `.env` ou no gerenciador de segredos.
4. Execute um único backend com o polling habilitado para cada bot.

O ISM usa long polling. Não é necessário publicar uma URL webhook. Se o bot já tiver um webhook configurado, o poller informa a incompatibilidade; ele não remove o webhook automaticamente.

## Vincular uma conta

1. Entre no ISM como `Admin` ou `Manager` do restaurante e abra **Integrações → Telegram**.
2. Use o bot indicado para consultar seu ID numérico com `/id` e informe esse ID na tela.
3. Selecione **Conectar Telegram**. O ISM gera um link temporário de uso único.
4. Abra o link no Telegram e pressione **Iniciar**. O vínculo só é confirmado quando o remetente corresponde ao ID informado.
5. Ative o recebimento de alertas quando desejar. Para revogar o vínculo, use **Desconectar** ou `/desvincular`.

Desativar o conector pausa as mensagens e alertas entregues pelo ISM, sem apagar o vínculo salvo. As preferências de outros canais não são alteradas.

## Consultas disponíveis

Com a conta vinculada, o usuário pode consultar pedidos, cardápio, alertas e informações da própria conta pelos comandos do bot. Texto livre segue para o assistente com o contexto autorizado do usuário e restaurante. Não há comandos para movimentar estoque, alterar pedidos, aprovar propostas ou efetuar pagamentos.

A conversa livre exige um provedor de IA configurado e acessível. Sem ele, comandos de consulta continuam disponíveis e o assistente informa que a conversa não está disponível.

## Segurança e operação

- O token do BotFather fica apenas no backend e não é retornado pela API.
- A identidade, o papel e o restaurante são conferidos para cada mensagem.
- O vínculo pertence a um usuário e a um restaurante; mudança de restaurante, inativação do usuário ou perda do papel gerencial revoga o acesso.
- O servidor guarda o cursor do polling para continuar após reinicializações. Em implantação com réplicas, apenas uma instância deve processar cada bot.
- Conversas são armazenadas no ISM; mensagens enviadas também ficam sujeitas às políticas do Telegram.

Para variáveis e endpoints, veja [Configuração local](../development/setup.md) e [Referência técnica do Telegram](../development/telegram.md).
