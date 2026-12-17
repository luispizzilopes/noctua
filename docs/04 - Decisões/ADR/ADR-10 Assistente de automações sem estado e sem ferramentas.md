---
tipo: adr
numero: 10
status: aceita
tags: [adr]
---
# ADR-10 — Assistente de automações: conversa sem estado e sem ferramentas

> [!info] Status: aceita

## Contexto
O usuário já tem o Claude Code autenticado no Noctua e deve conseguir pedir uma automação em linguagem natural (RN-I01 a RN-I09). A geração precisa ser segura (o Claude não pode ler nem alterar a máquina durante a conversa), revisável e reaproveitar as regras que já validam automações.

## Decisão
- **Sem estado no servidor.** O cliente reenvia o histórico a cada resposta (limites de mensagens e de caracteres). Isso simplifica cancelamento, reinício e testes, e evita amarrar a conversa a uma sessão do `claude` no disco (`ResumeSessionId`).
- **Sem ferramentas.** A chamada ao `IClaudeCodeRunner` nega todas as ferramentas conhecidas, não libera MCP, usa `MaxTurns = 1` e roda numa pasta temporária vazia. O Claude só devolve texto.
- **Caminhos pelo Noctua.** Quando o Claude pede um caminho, o usuário o informa e o Noctua valida (mesma inspeção do cadastro de espaços de trabalho) e devolve só fatos. Caminhos nunca são presumidos nem lidos.
- **Proposta = arquivo de importação.** Reaproveita análise, validação, resumo de revisão, hash e criação da importação, em vez de um segundo caminho de criação.
- **Guarda de privilégio mínimo** sobre a proposta (sem "sem restrições", `pushCode` só com pedido de PR, sem segredos, sem caminhos não informados), com devolução do erro ao Claude para corrigir.
- **Criação em rascunho**, com desfazer do que o pedido criou se algo falhar.

## Consequências
- Instruções de etapa dependem só da descrição do usuário e dos fatos do caminho; o Claude não lê o repositório para refiná-las (evolução futura).
- Cada resposta consome uso da conta; a interface avisa e limita o tamanho da conversa.
- O prompt do assistente acompanha o formato de importação; os valores dos enums vêm do código para não envelhecer.
