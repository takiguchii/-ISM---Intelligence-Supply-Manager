# Arquitetura dos agentes

Os agentes do ISM usam regras e dados do backend para gerar alertas, métricas e recomendações. O provedor de linguagem pode interpretar perguntas e redigir respostas; ele não é fonte de valores operacionais nem recebe acesso direto ao banco.

## Agentes e responsabilidades

| Agente | Responsabilidade | Execução |
| --- | --- | --- |
| Estoque (`stock`) | Consumo, saldo, estoque mínimo e risco de ruptura. | Análise periódica por restaurante e consultas de leitura. |
| Precificação (`pricing`) | Custo de ficha técnica, CMV, margem e simulação de preço. | Recálculo periódico e consultas de leitura; simulações não gravam preços. |
| Fornecedores (`suppliers`) | Histórico de preços, variações e comparação de fornecedores. | Análise periódica e consulta do histórico; não obtém cotação ao vivo. |
| Financeiro (`finance`) | Receita, despesas, pedidos pagos e desempenho de pratos. | Consultas de leitura e estimativas identificadas como projeção. |
| Assistente (`general`) | Conversa, roteamento de intenção e coordenação de consultas de especialistas. | Sob demanda, para usuários gerenciais autenticados. |

O scheduler opera por restaurante. Uma falha de execução não deve interromper os demais tenants. Veja os limiares, janelas e cálculos em [Agentes](../agentes/README.md) e nos documentos de cada domínio.

## Consultas e ferramentas

As ferramentas são registradas no backend por `IAgentToolRegistry`. O contrato associa domínio, versão, operação, papéis, limites e schema de entrada. O runtime recebe identidade e restaurante do usuário autenticado; o cliente/modelo não seleciona um tenant.

O catálogo de leitura inclui consultas de estoque, reposição simulada, custos e visão de pratos, simulação de preço, comparação histórica de fornecedores, resumo e projeção financeira, desempenho de pratos, pedidos recentes e contexto de alertas. A lista e os schemas ativos estão em `GET /api/assistant/tools`.

As ferramentas conversacionais registradas não executam compras, pagamentos, baixa de estoque ou alteração de preços. Quando existir uma proposta suportada pelo produto, ela exige revisão e autorização explícitas. Automações atuais são dry-run: registram execução simulada, sem alterar dados ou chamar serviços externos.

## Segurança e tenant

- Conversas e ferramentas exigem `Admin` ou `Manager` associado a um restaurante.
- Uma thread especialista fica limitada ao seu domínio; o assistente geral pode coordenar consultas entre especialistas.
- O registry valida allowlist, papel, formato do input, tempo de execução e recusa `restaurantId` enviado no input.
- O tenant é obtido da identidade autenticada e das consultas com escopo do restaurante.
- Segredos de provedores não são enviados ao frontend ou ao modelo.
- Ausência de dados, indisponibilidade e falhas parciais são indicadas explicitamente; o sistema não deve inventar valores.

## Provedores

O provider é uma dependência opcional para interpretação e síntese. As regras de negócio e consultas determinísticas continuam disponíveis sem o modelo. Os provedores suportados e a configuração por restaurante estão em [Instalação e configuração](../development/setup.md).

## Código-fonte

- Contratos e descritores: `backend/src/ISM.Application/Agents/`.
- Ferramentas e registry: `backend/src/ISM.Application/Services/Agents/`.
- Chat e orquestração: `backend/src/ISM.Application/Services/Assistant/`.
- Scheduler: `backend/src/ISM.API/HostedServices/AgentsBackgroundScheduler.cs`.
- Controller: `backend/src/ISM.API/Controllers/Assistant/AssistantController.cs`.
