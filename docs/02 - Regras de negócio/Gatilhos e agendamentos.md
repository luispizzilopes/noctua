---
tags: [noctua, regras]
prefixo: RN-G
---
# Gatilhos e agendamentos

Uma automação pode ter vários gatilhos ao mesmo tempo; qualquer um deles inicia uma nova execução.

| Tipo de gatilho | Como o usuário configura | Exemplo |
| --- | --- | --- |
| Intervalo | A cada X minutos, horas ou dias, opcionalmente dentro de uma janela de horário | A cada 2 h, das 08:00 às 20:00, em dias úteis |
| Horários fixos | Um ou mais horários por dia, com dias da semana ou do mês | 01:00 e 13:00, todos os dias |
| Data única | Uma data e hora específicas; roda uma vez e se desativa | 20/12/2026 às 09:00 |
| Expressão avançada | Expressão no formato cron | Toda 1ª segunda do mês às 07:00 |
| Manual | Botão "Executar agora", com opção de informar valores para as variáveis | Rodar a pesquisa fora de hora |
| Encadeado | Ao terminar outra automação, com condição opcional sobre o resultado dela | Ao terminar "Pesquisa" com status "encontrou algo" |

## Regras gerais
- **RN-G01.** Todo horário usa o fuso horário configurado na instância, que pode ser trocado por automação. Mudanças de horário de verão seguem o relógio local.
- **RN-G02.** A tela de cada automação mostra as próximas 5 execuções previstas, em linguagem natural ("amanhã às 01:00").
- **RN-G03.** O intervalo mínimo permitido é de 5 minutos, para proteger o limite de uso da conta. Configurável nas preferências.
- **RN-G04.** Um gatilho pode ter data de início, data de fim e número máximo de execuções.

## Execuções perdidas
*(máquina desligada, em repouso ou sistema fechado no horário)*
- **RN-G05.** Cada automação define o que fazer com horários perdidos: **ignorar**, **executar uma vez ao voltar** (padrão) ou **executar todas as perdidas** (limite de 10).
- **RN-G06.** Uma execução atrasada registra o horário previsto e o real, e fica marcada como "atrasada".
- **RN-G07.** O sistema avisa quando o horário de uma automação costuma cair com a máquina desligada (3 perdas seguidas).

## Sobreposição
*(gatilho dispara enquanto a execução anterior ainda roda)*
- **RN-G08.** Cada automação escolhe uma política: **pular** a nova (padrão), **enfileirar** para depois ou **cancelar a anterior** e começar a nova.
- **RN-G09.** Uma execução pulada é registrada no histórico com o motivo, sem gerar tarefa.

Relacionado: [[Automações]], [[Limites e concorrência]], [[Execuções e retorno]]
