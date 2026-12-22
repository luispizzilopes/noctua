# instance-settings Specification

## Purpose
Mantém as configurações globais da instância — fuso, limites padrão, horário de silêncio, resumo diário e retenções — que as demais regras usam como valor padrão.

## Requirements

### Requirement: Valores padrão da instância
O sistema SHALL iniciar as configurações com os padrões das regras: intervalo mínimo 5 min (RN-G03), 2 execuções simultâneas (RN-L01), 3 novas tentativas (RN-E06), 5 falhas seguidas para suspender (RN-E07), 5 itens por repetição (RN-S18), 3 refações após rejeição (RN-S25), prazo de aprovação de 24 h (RN-S09), retenção de logs de 90 dias (RN-E11) e de notificações de 30 dias (RN-N05).

#### Scenario: Instância nova
- **WHEN** o usuário consulta as configurações numa instância recém-configurada
- **THEN** todos os valores acima são devolvidos com os padrões listados

### Requirement: Fuso horário da instância
O sistema SHALL ter um fuso horário IANA configurável (padrão: fuso do sistema operacional na configuração inicial), usado em todos os horários de agendamento (RN-G01).

#### Scenario: Fuso inválido
- **WHEN** o usuário salva o fuso `America/Nao_Existe`
- **THEN** a resposta é 400 com mensagem em português e o fuso anterior é mantido

### Requirement: Limites editáveis com faixas seguras
O sistema SHALL permitir editar os limites padrão, recusando valores fora de faixa: intervalo mínimo ≥ 1 min, execuções simultâneas entre 1 e 10, novas tentativas entre 0 e 10, falhas para suspender ≥ 1, itens por repetição entre 1 e 100, refações entre 0 e 10, prazo de aprovação entre 1 h e 30 dias, retenções ≥ 1 dia.

#### Scenario: Concorrência acima do máximo
- **WHEN** o usuário salva 50 execuções simultâneas
- **THEN** a resposta é 400 indicando a faixa permitida

### Requirement: Horário de silêncio e resumo diário
O sistema SHALL guardar o horário de silêncio (início e fim, podendo cruzar a meia-noite, ou desligado) e o resumo diário (ligado ou não, horário e destino opcional), usados pelas notificações (RN-N08, RN-N12).

#### Scenario: Silêncio cruzando a meia-noite
- **WHEN** o usuário define silêncio de 23:00 a 07:00
- **THEN** a configuração é aceita e 02:00 é considerado dentro do período

### Requirement: Status da instância
O sistema SHALL expor o status da instância com versão do Noctua, pasta de dados em uso e fuso configurado.

#### Scenario: Consulta de status
- **WHEN** a interface consulta o status
- **THEN** a resposta traz versão, pasta de dados e fuso
