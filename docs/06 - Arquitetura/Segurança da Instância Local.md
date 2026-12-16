---
tipo: arquitetura
tags: [noctua, arquitetura, seguranca]
---
# Segurança da Instância Local

| Ameaça | Proteção | Regra |
| --- | --- | --- |
| Acesso pela rede | Kestrel escuta só em `127.0.0.1:15000` | RN-P09 |
| Site malicioso chamando `localhost` | Token local obrigatório (`Authorization: Bearer nct_...`) + CORS fechado | RN-P09 |
| DNS rebinding | `HostGuardMiddleware` aceita apenas `Host` = `127.0.0.1:15000` ou `localhost:15000` | RN-P09 |
| Vazamento de segredos | Cofre com Data Protection; segredos substituídos só no momento da execução; mascarados em logs | RN-P10 |
| Etapa fora do escopo | Diretório de trabalho fixo + `--allowedTools` + bloqueio de pastas sensíveis | RN-P01 a RN-P03 |
| Credenciais da conta Claude | Nunca lidas nem guardadas | Princípio 2 |

## Token local
- Gerado na primeira execução, mostrado uma vez na tela de configuração inicial e guardado só como hash (mesmo padrão do PAT `kdp_` do Kerdos, aqui `nct_`).
- O frontend guarda em `localStorage` com chave `noctua:token`.
- "Gerar novo" (`POST /api/v1/instance/token/rotate`) invalida o anterior na hora, inclusive as conexões abertas do hub.
- A configuração inicial (`POST /instance/setup`) só funciona sem token ativo e recusa `Origin` que não seja `127.0.0.1` ou `localhost`.
- Token perdido: `ExtendFile.Noctua.Presentation --reset-token`, na própria máquina, apaga o token e libera a configuração inicial sem tocar nos outros dados.
- `Host` aceito: só `127.0.0.1:<porta>` e `localhost:<porta>`. No Vite de desenvolvimento, o proxy precisa de `changeOrigin: true`.
