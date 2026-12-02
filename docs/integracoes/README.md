# Integrações do ISM

Esta pasta explica o que cada integração faz, como ativá-la e quais dados trafegam. O estado de ativação pertence ao restaurante e pode ser alterado na tela **Integrações**. No momento, os controles funcionais são Telegram, iFood e Planilhas. Os demais cartões são informativos e ainda não podem ser ativados.

## Estado e fluxo de ativação

```text
Usuário gerente
      |
      v
Tela Integrações -- GET/PUT --> API do ISM -- salva --> Restaurante no banco
      |                             |
      +-- mostra estado salvo       +-- valida pré-requisitos do conector
```

O backend confere o estado antes de permitir operações protegidas. Desativar uma integração pausa o uso no ISM; as credenciais salvas permanecem guardadas para uma ativação posterior. iFood só pode ser ativado quando as credenciais passam pela validação de autenticação e de acesso ao catálogo.

## Integrações documentadas

- [iFood](ifood.md): valida credenciais e envia categorias e pratos do cardápio ISM para o catálogo do iFood.
- [Telegram](telegram.md): vincula um usuário e entrega mensagens ao assistente e alertas do restaurante.
- [Planilhas](planilhas.md): importa arquivos com prévia, confirmação e histórico.
- [Outros cartões](outros.md): situação de 99Food, Cardápio Digital, Stone e Fornecedores.

## Rotas de estado

Administradores e gerentes vinculados a um restaurante usam `GET /api/me/restaurant/integrations` e `PUT /api/me/restaurant/integrations/{integrationId}`. O Super Admin usa as rotas equivalentes `/api/restaurants/{restaurantId}/integrations`.

IDs aceitos atualmente: `telegram`, `ifood` e `planilhas`. A API rejeita IDs de integrações que ainda não estão disponíveis.
