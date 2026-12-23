---
tipo: adr
numero: 15
status: aceita
tags: [adr]
---
# ADR-15 — Conversas do assistente gravadas e aplicação única

> [!info] Status: aceita

## Contexto
A conversa do assistente (ADR-10) vivia só na memória da tela: fechar a aba apagava tudo e nada impedia reabrir o chat e aplicar a mesma proposta de novo. A edição só era acessível de dentro de cada automação.

## Decisão
- **Conversa gravada** no SQLite local (`AssistantConversation` com `AssistantMessage`); o servidor monta o histórico e o cliente envia só a mensagem nova. Substitui "sem estado no servidor" do ADR-10; o restante (sem ferramentas, caminhos pelo Noctua, proposta = arquivo de importação, rascunho) continua.
- **Alvo por conversa, deduzido pelo Claude** (criar ou editar uma automação existente), sem seletor na tela: o Claude vê o catálogo de nomes e descrições e devolve `target` (nome exato); o servidor carrega a automação e refaz o turno em modo de edição. O alvo é fixo depois de definido (pelo atalho do editor, pelo Claude ou pela criação aplicada).
- **Estado da proposta** (pendente, aplicada, descartada, substituída) e **aplicação única** por transição atômica `Pending → Applied` no mesmo commit da automação; repetição responde 409.
- **Tela própria** na sidebar, com lista de conversas; rotas antigas redirecionam.

## Consequências
- Texto e caminhos digitados ficam no banco local; a guarda continua barrando segredos e o usuário pode excluir a conversa.
- A API `/assistant/messages` e `/assistant/create` é substituída por `/assistant/conversations`.
- Sem desfazer aplicação nem limpeza automática (fora de escopo).

Relacionado: [[Assistente de automações]] (RN-I14 a RN-I21), [[ADR-10 Assistente de automações sem estado e sem ferramentas]].
