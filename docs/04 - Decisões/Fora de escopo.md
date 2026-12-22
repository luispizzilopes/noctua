---
tags: [noctua, decisoes, escopo]
---
# Fora de escopo (versão inicial)

- Versão hospedada, contas multiusuário ou compartilhamento de instância
- Login ou gestão de credenciais da conta Claude dentro do sistema
- Merge automático de PRs (RN-P08)
- Provedores de LLM além da Anthropic (RN-M08)
- Gatilhos por eventos externos (webhook, e-mail recebido, arquivo alterado). Aguardar um callback no meio de uma execução **entra** ([[Etapas HTTP]], RN-H29); iniciar uma automação por chamada externa continua fora
- Túnel embutido ou gerenciado para o callback: o usuário monta o seu e informa a URL pública base (RN-H37)
- Notificações por canais externos (e-mail, Slack, WhatsApp, celular)
- Etapas ou itens de repetição rodando em paralelo dentro de uma mesma execução

Relacionado: [[Registro de decisões]]
