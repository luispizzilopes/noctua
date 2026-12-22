---
tipo: arquitetura
tags: [noctua, arquitetura, seguranca]
---
# Segurança da Instância Local

| Ameaça | Proteção | Regra |
| --- | --- | --- |
| Acesso pela rede | Kestrel escuta só em `127.0.0.1:15000` | RN-P09 |
| Site malicioso chamando `localhost` | Token local obrigatório (`Authorization: Bearer nct_...`) + CORS fechado | RN-P09 |
| DNS rebinding | `HostGuardMiddleware` aceita apenas `Host` = `127.0.0.1:15000`, `localhost:15000` ou `noctua.internal:15000` (nome fixo, RN-O10) | RN-P09 |
| Vazamento de segredos | Cofre com Data Protection; segredos substituídos só no momento da execução; mascarados em logs | RN-P10 |
| Etapa fora do escopo | Diretório de trabalho fixo + `--allowedTools` + bloqueio de pastas sensíveis | RN-P01 a RN-P03 |
| Credenciais da conta Claude | Nunca lidas nem guardadas | Princípio 2 |
| Rota de entrada do callback | Única rota fora do Bearer; token de uso único derivado e guardado como hash, resposta genérica idêntica, 202 sem eco, limite de corpo, rate limit por token e por origem, sem CORS, validação opcional do remetente | RN-H30, RN-H35 a RN-H38 |
| Token de callback em logs | Caminho mascarado (`/api/v1/callbacks/••••`), token no mascarador da execução | RN-H44 |

## Token local
- Gerado na primeira execução, mostrado uma vez na tela de configuração inicial e guardado só como hash (mesmo padrão do PAT `kdp_` do Kerdos, aqui `nct_`).
- O frontend guarda em `localStorage` com chave `noctua:token`.
- "Gerar novo" (`POST /api/v1/instance/token/rotate`) invalida o anterior na hora, inclusive as conexões abertas do hub.
- A configuração inicial (`POST /instance/setup`) só funciona sem token ativo e recusa `Origin` que não seja `127.0.0.1`, `localhost` ou `noctua.internal`.
- Sem token no navegador (primeiro acesso, dados do site apagados, outro navegador, token recusado): a interface pede um sozinha em `POST /api/v1/instance/session`, sem tela nem formulário. A rota aceita só `Origin` local, configura a instância se ainda não foi e emite um token a mais, sem invalidar os dos outros navegadores. O token fica no `localStorage` e o hash no banco (`~/.noctua`), então reiniciar o computador não pede nada.
- "Gerar novo" (`token/rotate`) revoga todos os tokens; cada navegador pede o seu de novo sozinho.
- Consequência assumida: quem alcança `127.0.0.1:15000` consegue um token. Ele protege contra sites (checagem de `Origin`, `Host` e CORS fechado), não contra outro processo ou usuário da mesma máquina, que já alcança o banco e o `--reset-token`.
- `ExtendFile.Noctua.Presentation --reset-token` continua existindo: apaga todos os tokens e libera a configuração inicial.
- `Host` aceito: só `127.0.0.1:<porta>`, `localhost:<porta>` e `noctua.internal:<porta>`. Outros subdomínios de `.internal` não passam. No Vite de desenvolvimento, o proxy precisa de `changeOrigin: true`.

## Rota de callback (exceção ao Bearer)
- `POST|PUT /api/v1/callbacks/{token}` é a **única** rota fora do Bearer além da configuração inicial e da sessão. Ela é marcada pelo atributo `PublicCallbackEndpoint`; um teste de arquitetura lista as rotas anônimas e falha com qualquer outra.
- O `HostGuardMiddleware` aceita o `Host` da URL pública base (configurada em Configurações) **somente** nessa rota. Todas as outras, o hub e a interface continuam só com `127.0.0.1`, `localhost` e `noctua.internal`, então um nome apontado para `127.0.0.1` por DNS rebinding só alcança a rota que exige o token.
- O token tem 32 bytes (`HMAC-SHA256(callbackKey, stepRunId)`, chave em `keys/`), vale para uma chamada e fica no banco só como `SHA-256`. Token inexistente, consumido, expirado ou cancelado seguem o mesmo caminho de código e dão a mesma resposta.
- Limites: corpo de 1 MB (até 5 MB), 10 chamadas por minuto por token e 60 por origem. O `X-Forwarded-For` **não** é confiado (decisão explícita): atrás de túnel o IP é o do túnel, então o limite por token é o que protege a espera e o por origem é um teto grosseiro.
- A rota não emite token de sessão, não lê dados da instância e não chama outra rota.
