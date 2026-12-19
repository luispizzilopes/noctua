---
tipo: arquitetura
tags: [noctua, arquitetura, seguranca]
---
# Segurança da Instância Local

| Ameaça | Proteção | Regra |
| --- | --- | --- |
| Acesso pela rede | Kestrel escuta só em `127.0.0.1:15000` | RN-P09 |
| Site malicioso chamando `localhost` | Token local obrigatório (`Authorization: Bearer nct_...`) + CORS fechado | RN-P09 |
| DNS rebinding | `HostGuardMiddleware` aceita apenas `Host` = `127.0.0.1:15000`, `localhost:15000` ou `noctua.localhost:15000` (nome fixo, RN-O10) | RN-P09 |
| Vazamento de segredos | Cofre com Data Protection; segredos substituídos só no momento da execução; mascarados em logs | RN-P10 |
| Etapa fora do escopo | Diretório de trabalho fixo + `--allowedTools` + bloqueio de pastas sensíveis | RN-P01 a RN-P03 |
| Credenciais da conta Claude | Nunca lidas nem guardadas | Princípio 2 |

## Token local
- Gerado na primeira execução, mostrado uma vez na tela de configuração inicial e guardado só como hash (mesmo padrão do PAT `kdp_` do Kerdos, aqui `nct_`).
- O frontend guarda em `localStorage` com chave `noctua:token`.
- "Gerar novo" (`POST /api/v1/instance/token/rotate`) invalida o anterior na hora, inclusive as conexões abertas do hub.
- A configuração inicial (`POST /instance/setup`) só funciona sem token ativo e recusa `Origin` que não seja `127.0.0.1`, `localhost` ou `noctua.localhost`.
- Sem token no navegador (primeiro acesso, dados do site apagados, outro navegador, token recusado): a interface pede um sozinha em `POST /api/v1/instance/session`, sem tela nem formulário. A rota aceita só `Origin` local, configura a instância se ainda não foi e emite um token a mais, sem invalidar os dos outros navegadores. O token fica no `localStorage` e o hash no banco (`~/.noctua`), então reiniciar o computador não pede nada.
- "Gerar novo" (`token/rotate`) revoga todos os tokens; cada navegador pede o seu de novo sozinho.
- Consequência assumida: quem alcança `127.0.0.1:15000` consegue um token. Ele protege contra sites (checagem de `Origin`, `Host` e CORS fechado), não contra outro processo ou usuário da mesma máquina, que já alcança o banco e o `--reset-token`.
- `ExtendFile.Noctua.Presentation --reset-token` continua existindo: apaga todos os tokens e libera a configuração inicial.
- `Host` aceito: só `127.0.0.1:<porta>`, `localhost:<porta>` e `noctua.localhost:<porta>`. Outros subdomínios de `.localhost` não passam. No Vite de desenvolvimento, o proxy precisa de `changeOrigin: true`.
