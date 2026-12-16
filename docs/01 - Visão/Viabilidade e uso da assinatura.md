---
tags: [noctua, visao, licenca]
---
# Viabilidade e uso da assinatura

**Conclusão:** a ideia é viável. O Claude Code roda sem interface com `claude -p "..."`, e pode ser agendado. O ponto de atenção é *como* o sistema usa a conta do usuário.

## Uso pessoal × produto de terceiros
- **Uso pessoal** (automatizar as próprias tarefas com a própria assinatura): permitido.
- **Produto que oferece login do claude.ai ou usa os limites da assinatura de outras pessoas**: a Anthropic não permite sem aprovação prévia, inclusive para agentes feitos com o Agent SDK.

## Como o Noctua fica do lado certo
- ✅ Chama o `claude` CLI oficial já instalado; cada usuário faz login sozinho, direto no Claude Code.
- ✅ Oferece a alternativa de `ANTHROPIC_API_KEY` para quem preferir cobrança por uso.
- ❌ Não implementa fluxo OAuth próprio, não lê token do Keychain, não embute credenciais.
- ❌ Não existe versão hospedada.

> [!warning] Ressalva
> Os termos mudam e há interpretação envolvida. Antes de divulgar o projeto, ler a política atual do Claude Code / Agent SDK e deixar no README que cada usuário é responsável por usar a própria assinatura conforme os termos.

## Disponibilidade
O sistema só roda enquanto a máquina e a instância estão ligadas. Ver RN-L07 em [[Limites e concorrência]] e execuções perdidas em [[Gatilhos e agendamentos]].

Relacionado: [[Visão geral e princípios]], [[Fora de escopo]]
