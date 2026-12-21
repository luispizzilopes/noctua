---
tags: [noctua, regras, seguranca]
prefixo: RN-P
---
# Permissões e segurança

Como as execuções rodam sem ninguém olhando, cada etapa só pode fazer o que foi explicitamente liberado para ela.

## Espaços de trabalho
- **RN-P01.** O usuário cadastra os espaços de trabalho (pastas ou repositórios) que o sistema pode usar. Uma etapa só lê e escreve dentro do espaço atribuído a ela.
- **RN-P02.** Pastas sensíveis (pasta pessoal inteira, chaves SSH, configurações de credenciais) não podem ser cadastradas.
- **RN-P03.** Uma etapa sem espaço de trabalho roda em uma pasta temporária isolada, apagada ao fim da execução depois que os artefatos forem guardados.

## Permissões por etapa
| Permissão | Padrão | Observação |
| --- | --- | --- |
| Ler arquivos do espaço de trabalho | Liberada | — |
| Criar e alterar arquivos | Bloqueada | Liberada por padrão nos tipos Arquivos, Coleta e Código |
| Excluir arquivos | Bloqueada | Sempre exige liberação explícita |
| Buscar na web e ler páginas | Bloqueada | Pode ser limitada a uma lista de sites |
| Executar comandos | Bloqueada | Por lista de comandos permitidos (ex.: testes, git, gh) |
| Usar integrações (MCP) | Bloqueada | Por integração (ex.: Google Sheets, Kerdos) |
| Enviar código e abrir PR | Bloqueada | Nunca envia para a branch principal |

- **RN-P04.** O modo "sem restrições" existe apenas para usuários avançados, exige confirmação dupla e mostra um selo de alerta na automação e em cada execução.
- **RN-P11.** A aba "Ferramentas" mostra o que está instalado na máquina (linguagens, gerenciadores de pacotes e ferramentas de um catálogo fixo) e sugere os comandos para liberar em "Executar comandos". Só roda `--version` dos programas do catálogo; nada é instalado nem alterado.
- **RN-P12.** A aba "Integrações (MCP)" lista o que o Claude Code da máquina tem configurado (`claude mcp list`), com o estado de cada uma e o nome para liberar em "Usar integrações (MCP)". Mostra só nome, host ou programa e estado: argumentos, cabeçalhos e arquivos de configuração do Claude nunca são lidos ou exibidos.
- **RN-P05.** Ação não permitida é negada, registrada no log e listada no resultado ("ações bloqueadas"), para o usuário decidir se libera.

## Repositórios de código
- **RN-P06.** Alterações de código sempre acontecem em uma branch nova (`noctua/<automação>/<data>`), a partir da branch base configurada.
- **RN-P07.** Antes de começar, o sistema verifica se o repositório está limpo. Com alterações locais não salvas, a etapa não mexe nelas: trabalha em uma cópia isolada ou falha com aviso, conforme configuração.
- **RN-P08.** Merge automático não é permitido na versão inicial.

## Acesso à instância
- **RN-P09.** Interface e API só aceitam conexões da própria máquina e exigem um token de acesso local, gerado na instalação. O `Host` aceito é só `127.0.0.1`, `localhost` e o nome local fixo `noctua.localhost` (RN-O10), sempre na porta da instância.
- **RN-P10.** Segredos usados pelas automações ficam em um cofre local, são referenciados por nome nas instruções e nunca aparecem em logs ou tarefas.
