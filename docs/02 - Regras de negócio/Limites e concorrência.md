---
tags: [noctua, regras]
prefixo: RN-L
---
# Limites e concorrência

O sistema protege o limite de uso da conta do usuário e a integridade dos espaços de trabalho.

- **RN-L01.** Execuções simultâneas limitadas (padrão: 2, configurável). As demais ficam "Na fila", em ordem de horário previsto.
- **RN-L02.** Duas execuções nunca escrevem no mesmo espaço de trabalho ao mesmo tempo. A segunda espera na fila, mesmo havendo vaga.
- **RN-L03.** Prioridade por automação (alta, normal, baixa) para ordenar a fila.
- **RN-L04.** Quando o Claude Code informar que o limite de uso foi atingido, o sistema pausa a fila inteira até o horário de liberação e avisa o usuário. Execuções afetadas seguem RN-E06.
- **RN-L05.** Orçamento por automação (máximo de execuções por dia e, com chave de API, custo máximo por mês). Ao atingir, a automação pausa até o próximo período.
- **RN-L06.** Painel de consumo por automação e por modelo nos últimos 7 e 30 dias.

## Disponibilidade
- **RN-L07.** O sistema só executa enquanto está rodando na máquina. Oferece iniciar junto com o sistema operacional (`launchd` no macOS, `systemd` de usuário no Linux, tarefa agendada ao fazer logon no Windows, [[Plataformas]]) e alerta quando não há como garantir execução nos horários.
- **RN-L08.** Ao iniciar, retoma execuções interrompidas marcando a etapa em curso como falha temporária, sujeita a nova tentativa. Em etapa de polling, a consulta em voo conta como falha consecutiva de consulta e a requisição inicial não é reenviada ([[Etapas HTTP]], RN-H23).
- **Vaga por consulta (polling).** Uma etapa de polling ocupa vaga de execução simultânea só durante cada consulta; entre duas, a execução fica Aguardando, sem vaga, e volta pela fila comum, respeitando a prioridade (RN-L03, RN-H23).

## Valores padrão
| Limite | Padrão | Regra |
| --- | --- | --- |
| Intervalo mínimo entre execuções | 5 min | RN-G03 |
| Execuções simultâneas | 2 | RN-L01 |
| Novas tentativas por etapa | 3 | RN-E06 |
| Falhas seguidas para suspender | 5 | RN-E07 |
| Itens por repetição | 5 | RN-S18 |
| Refazer etapa após rejeição | 3 | RN-S25 |
| Prazo de aprovação | 24 h | RN-S09 |
| Retenção de logs | 90 dias | RN-E11 |
| Retenção de notificações | 30 dias | RN-N05 |
