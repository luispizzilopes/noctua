---
tags: [noctua, regras]
prefixo: RN-K
---
# Kanban e TODO

Todo resultado vira tarefa em um destino escolhido pelo usuário: um quadro Kanban criado por ele ou uma TODO list.

## Destinos
- **RN-K01.** O usuário cria quantos quadros quiser, com nome e colunas próprias. Colunas podem ser renomeadas, reordenadas e removidas.
- **RN-K02.** O usuário cria quantas TODO lists quiser. Cada item tem dois estados: pendente e concluído.
- **RN-K03.** Toda automação aponta para um destino padrão. Cada etapa pode sobrescrevê-lo.
- **RN-K04.** Um quadro ou lista não pode ser excluído enquanto alguma automação ativa apontar para ele.

## Quando uma tarefa é criada
| Modo | Cria tarefa | Indicado para |
| --- | --- | --- |
| Uma por execução (padrão) | Uma tarefa com o resultado final, atualizada conforme as etapas avançam | Pipelines como Pesquisa → Plano → PR |
| Uma por etapa | Uma tarefa para cada etapa concluída | Revisão separada por etapa |
| Uma por item encontrado | Uma tarefa para cada item de uma lista do retorno | Pesquisas com vários achados |
| Só em exceções | Tarefa apenas em falha, aprovação pendente ou ação bloqueada | Rotinas como atualizar planilha |

- **RN-K05.** Execuções "Puladas" não geram tarefa. "Concluída sem ação" gera tarefa apenas se o usuário ligar essa opção.
- **RN-K06.** Aprovações pendentes sempre geram tarefa, com botões para aprovar ou rejeitar direto no cartão.

## Conteúdo da tarefa
- **RN-K07.** Toda tarefa tem: título, resumo, estado da execução, etiquetas, data, artefatos (links, arquivos, PR) e link para o detalhe da execução.
- **RN-K08.** O usuário define a coluna de entrada por estado (ex.: sucesso → "Para revisar"; falha → "Problemas"; aguardando aprovação → "Decidir").
- **RN-K09.** No modo "uma por execução", o cartão se move sozinho entre colunas conforme o estado muda, até o usuário mexer nele. Depois disso, o sistema só atualiza o conteúdo, nunca a coluna.

## Duplicatas e interação
- **RN-K10.** Se uma nova tarefa for equivalente a uma existente e não concluída da mesma automação (mesmo PR, URL ou título normalizado), o sistema atualiza a existente e anota a recorrência.
- **RN-K11.** A partir de uma tarefa o usuário pode: abrir a execução, reexecutar, aprovar ou rejeitar, e **disparar outra automação usando a tarefa como entrada**.
- **RN-K12.** Tarefas também podem ser criadas manualmente, sem vínculo com execução.
