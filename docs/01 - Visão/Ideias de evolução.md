---
tags: [noctua, visao, ideias]
---
# Ideias de evolução

Ideias selecionadas para próximas versões. Ainda não têm regras `RN-*` nem mudança no OpenSpec; quando forem priorizadas, viram proposta (`/opsx:propose`).

## 1. Aprovação humana entre etapas
Uma etapa pode pausar a execução e esperar um "aprovar" ou "rejeitar" na interface.
- A execução fica em estado de espera e avisa o usuário pelas notificações existentes.
- Dá segurança em etapas com efeito externo (PR, e-mail, planilha) sem precisar de `--dangerously-skip-permissions`.
- A rejeição encerra a execução (ou desvia a cascata) com o motivo registrado.
- A automação define um tempo máximo de espera; ao estourar, cancela ou segue, conforme a configuração.

Relacionado: [[Etapas e cascata]], [[Notificações]], [[Permissões e segurança]]

## 2. Reexecutar a partir de uma etapa
Quando a etapa 4 de 6 falha, retoma dali com o contexto das etapas anteriores, sem refazer tudo.
- Economiza o limite de uso da assinatura.
- Reaproveita as saídas já gravadas das etapas concluídas.
- A nova execução registra de qual execução e de qual etapa ela partiu.

Relacionado: [[Etapas e cascata]], [[Execuções e retorno]], [[Limites e concorrência]]

## 3. Saídas tipadas entre etapas
Cada etapa declara um JSON de saída com schema, e a etapa seguinte valida esse contrato.
- Torna a cascata mais previsível e facilita condições sobre o resultado.
- Violação do schema vira erro claro na etapa que produziu, não na que consumiu.
- O assistente de automações pode sugerir o schema a partir do objetivo da etapa.

Relacionado: [[Etapas e cascata]], [[Assistente de automações]]

## 4. Tags e pastas para automações
Organização da lista quando passa de algumas dezenas de automações.
- Tags livres, filtráveis e combináveis.
- Pastas opcionais dentro de um espaço de trabalho.
- Entram no import/export da automação.

Relacionado: [[Automações]]
