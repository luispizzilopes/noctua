---
tags: [noctua, regras]
prefixo: RN-E
---
# Execuções e retorno

Toda execução termina em um estado final e entrega ao usuário o retorno do Claude, mesmo quando falha ou não encontra nada.

## Estados de uma execução
| Estado | Quando acontece | Final? |
| --- | --- | --- |
| Agendada | Gatilho previsto, ainda não chegou a hora | Não |
| Na fila | Hora chegou, aguardando vaga | Não |
| Em andamento | Alguma etapa está rodando | Não |
| Aguardando | Entre etapas, por atraso ou horário configurado | Não |
| Aguardando aprovação | Ligação exige aprovação manual | Não |
| Concluída | Todas as etapas terminaram com sucesso | Sim |
| Concluída sem ação | Uma condição de cascata foi falsa | Sim |
| Concluída com falhas | Etapa opcional ou parte dos itens de uma repetição falhou | Sim |
| Falhou | Etapa obrigatória falhou depois das tentativas | Sim |
| Rejeitada | Usuário rejeitou uma aprovação e escolheu encerrar | Sim |
| Cancelada | Usuário ou política de sobreposição cancelou | Sim |
| Expirada | Aprovação não respondida no prazo | Sim |
| Pulada | Política de sobreposição descartou | Sim |

## Andamento e retorno
- **RN-E01.** Durante a execução, o usuário acompanha em tempo real a etapa atual e o que o Claude está fazendo (buscas, arquivos lidos e alterados, comandos).
- **RN-E02.** Ao fim de cada etapa, o retorno padronizado (RN-S12) é guardado. Ao fim da execução, o sistema monta o **resultado final**: estado, resumo de cada etapa, artefatos, duração, modelos usados e consumo.
- **RN-E03.** O resultado final é sempre entregue no destino da automação ([[Kanban e TODO]]) e pode gerar notificação ([[Notificações]]).
- **RN-E04.** O usuário pode cancelar a qualquer momento. O que já foi feito não é desfeito, e o resultado lista as alterações parciais.

## Falhas e novas tentativas
- **RN-E05.** Cada etapa tem tempo máximo (padrão: 30 min; código: 90 min). Ao estourar, a etapa é interrompida e conta como falha.
- **RN-E06.** Falhas temporárias (limite de uso, rede, modelo indisponível) geram nova tentativa com espera crescente, até o máximo configurado (padrão: 3). Falhas de configuração não geram nova tentativa.
- **RN-E07.** Depois de 5 execuções seguidas com "Falhou", a automação passa para "Suspensa por erro" e o usuário é avisado.
- **RN-E08.** O usuário pode **reexecutar** uma execução terminada, do início ou a partir da etapa que falhou, reaproveitando as saídas anteriores.

## Histórico
- **RN-E09.** Toda execução fica no histórico com: gatilho, versão da automação, horários previsto e real, estado, retorno de cada etapa e log completo.
- **RN-E10.** O histórico pode ser filtrado por automação, estado, período e etiqueta.
- **RN-E11.** Logs completos são guardados por 90 dias (configurável); resumos e resultados finais ficam sem prazo.
