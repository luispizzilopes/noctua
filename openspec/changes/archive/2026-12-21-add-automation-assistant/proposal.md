## Why

Montar uma automação hoje exige entender etapas, permissões, gatilhos e destino. Quem já tem o Claude Code autenticado no Noctua deveria só descrever o que precisa, em linguagem natural, e receber a automação pronta. Quando faltar informação que só a pessoa tem, como o caminho de um arquivo ou de um repositório, o assistente pergunta em vez de inventar.

## What Changes

- Novo assistente de automações: o usuário conversa com o Claude (via `IClaudeCodeRunner`, sem ferramentas e sem acesso ao disco) e descreve o que quer; o Claude faz perguntas de esclarecimento e devolve uma **proposta de automação** no mesmo formato de importação (`.noctua.json`).
- O Claude **pede caminhos** de arquivos e repositórios sempre que a automação precisar deles. O Noctua valida cada caminho informado (existe, é pasta ou repositório git, não é pasta sensível) e devolve ao Claude só fatos (tipo, branch padrão, nomes de arquivos de projeto), nunca o conteúdo da pasta.
- A proposta passa pelas mesmas validações da importação e vira um **resumo para revisão** (etapas, instruções, permissões, comandos, sites, pendências), como em RN-A14. Se for inválida, os erros voltam ao Claude para corrigir.
- Ao confirmar, o Noctua cria a automação **como rascunho** (nunca ativa sozinho), cadastra ou reaproveita os espaços de trabalho pelos caminhos informados e resolve as pendências.
- Privilégio mínimo por padrão: nada de modo "sem restrições", envio de código só quando o usuário pediu PR, nenhum segredo no texto.
- Frontend: botão "Criar com Claude" em Automações abre uma página de conversa com cartões para informar caminhos, revisão da proposta e "Criar rascunho".

## Capabilities

### New Capabilities
- `automation-assistant`: conversa, protocolo de resposta, pedido e validação de caminhos, validação da proposta, privilégio mínimo e criação do rascunho.
- `frontend-automation-assistant`: tela de conversa, cartões de caminho, revisão e criação.

### Modified Capabilities
(nenhuma)

## Impact

- Backend: módulo `AutomationAssistant` (Application: commands/queries, serviço de prompt e de parsing; Presentation: `AutomationAssistantController`), reaproveitando `IClaudeCodeRunner`, a análise e a confirmação de importação, os espaços de trabalho e a regra de pastas sensíveis.
- Frontend: página `/automations/assistant`, service, hooks, e o botão em Automações.
- Docs: nova regra de negócio `Assistente de automações` (RN-I01 em diante) e ADR sobre conversa sem estado e sem ferramentas.
- Consumo: cada turno usa o Claude Code da conta do usuário; a interface avisa e limita o número de turnos.
- Depende das mudanças de backend 1–15 e de `add-frontend`.
