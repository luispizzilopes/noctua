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
| Aguardando | Entre etapas, por atraso ou horário configurado, ou entre consultas de uma etapa de polling (motivo "consultando", com a próxima consulta prevista; [[Etapas HTTP]], RN-H23) ou esperando o callback de uma etapa HTTP com callback (motivo "chamada", com o prazo; RN-H32) | Não |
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
- **RN-E06.** Falhas temporárias (limite de uso, rede, modelo indisponível) geram nova tentativa com espera crescente, até o máximo configurado (padrão: 3). Falhas de configuração não geram nova tentativa. A etapa HTTP segue a mesma política, com POST e PATCH sem repetição por padrão ([[Etapas HTTP]], RN-H07).
- **RN-E07.** Depois de 5 execuções seguidas com "Falhou", a automação passa para "Suspensa por erro" e o usuário é avisado.
- **RN-E08.** O usuário pode **reexecutar** uma execução terminada, em qualquer estado final (exceto "Pulada"): do início, a partir da etapa que falhou ou a partir de qualquer etapa que ela percorreu (RN-E12). A nova execução usa a mesma versão da automação da original, mesmo que exista uma mais nova, e referencia a original. Uma execução ainda em andamento precisa ser cancelada antes.

## Reexecução a partir de uma etapa
- **RN-E12.** A reexecução pode partir de **qualquer etapa do caminho que a execução percorreu**. O caminho vem do que rodou, e não da definição: com ramos e condições, uma etapa que a execução não alcançou (ex.: "Plano", numa execução "Concluída sem ação" depois da Pesquisa) não pode ser escolhida. Dentro de uma repetição por item, a nova execução recomeça no **início do bloco** e repete todos os itens (RN-S17); retomar só os itens que falharam não é possível.
- **RN-E13.** As saídas das etapas anteriores ao ponto de partida são **reaproveitadas**: aparecem como "Reaproveitada", com a referência à execução de origem, sem chamar o Claude e sem registrar consumo de uso. Vale a saída que as etapas seguintes viram, inclusive a versão editada numa aprovação (RN-S08). O usuário pode ajustar, **só para a nova execução**, a instrução da etapa escolhida e os valores das variáveis; os ajustes ficam registrados e não criam versão da automação (RN-A08).
- **RN-E14.** A nova execução guarda a origem: a execução original, a etapa escolhida e os ajustes. Antes de confirmar, o usuário vê a data das saídas reaproveitadas e o que as etapas reaproveitadas já fizeram fora do Noctua (PR aberto, branch, arquivos), que não é desfeito. Ao refazer uma etapa de código, a nova tentativa usa uma branch com sufixo de refação (`noctua/<automação>/<data>-<item>-r<N>`, RN-S21), sem alterar a da original, e parte da branch base atual, não do estado da execução original. A execução retomada conta como qualquer outra nas falhas seguidas (RN-E07), exceto as de teste.

## Histórico
- **RN-E09.** Toda execução fica no histórico com: gatilho, versão da automação, horários previsto e real, estado, retorno de cada etapa e log completo.
- **RN-E10.** O histórico pode ser filtrado por automação, estado, período e etiqueta.
- **RN-E11.** Logs completos são guardados por 90 dias (configurável); resumos e resultados finais ficam sem prazo.
