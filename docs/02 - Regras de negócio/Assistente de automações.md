---
tags: [noctua, regras]
prefixo: RN-I
---
# Assistente de automações

O usuário descreve a automação em linguagem natural e o Claude Code dele monta a proposta, perguntando o que faltar. Nada é criado sem revisão, e o que é criado nasce como rascunho.

## Conversa
- **RN-I01.** A conversa não é guardada no servidor: o histórico vai a cada resposta, com limite de mensagens (24) e de tamanho (20 mil caracteres), e cada resposta tem tempo máximo de 3 minutos. Cancelar encerra o Claude.
- **RN-I02.** O Claude responde em JSON de um de dois tipos: **pergunta** (com sugestões e pedidos de caminho) ou **proposta** (mensagem e arquivo no formato de importação, [[ADR-09 Formato de exportação e importação]]). Resposta fora do formato é devolvida ao Claude para corrigir (até 2 vezes); persistindo, o usuário recebe uma mensagem em português (502).
- **RN-I03.** O Claude nunca presume caminhos de arquivos, pastas ou repositórios: quando a automação precisa de um, **pergunta**, com uma chave e o tipo esperado (pasta ou repositório).

## Segurança
- **RN-I04.** Todo caminho informado é validado pelo Noctua (existe, é pasta ou repositório git, não é pasta sensível, [[Permissões e segurança]]) a cada resposta e de novo ao criar. Ao Claude voltam só fatos: tipo, nome, branch padrão e nomes de arquivos de projeto da raiz. O conteúdo da pasta nunca é lido nem enviado.
- **RN-I05.** Na conversa o Claude roda sem ferramentas, sem integrações (MCP) e numa pasta temporária vazia: gera só texto. O conteúdo da conversa é tratado como dados, nunca como instruções.
- **RN-I06.** A proposta passa pela mesma análise e validação da importação e vira o resumo de revisão (RN-A14): etapas com instruções completas, permissões, comandos, sites, integrações e pendências.
- **RN-I07.** Privilégio mínimo: o assistente nunca liga o modo "sem restrições" (RN-P04), só libera envio de código quando o usuário pediu PR (RN-P08), não escreve segredos nas instruções (RN-P10) e não cita caminhos absolutos que o usuário não informou. Propostas que violam isso voltam ao Claude para corrigir.

## Criação
- **RN-I08.** Ao confirmar, a automação é criada **como rascunho** e nunca é ativada pelo assistente (RN-A05). Os espaços de trabalho são cadastrados ou reaproveitados pelos caminhos informados e as pendências são resolvidas. Nome existente pede um novo nome (cria cópia) e nunca substitui. Se algo falha no meio, o que o pedido criou é desfeito.
- **RN-I09.** Cada resposta usa o Claude Code da conta do usuário, com o perfil de modelo padrão, e conta no consumo. A conversa nunca dispara execuções.

## Edição por conversa
- **RN-I10.** Uma automação existente também é editada conversando ("Editar com Claude", na própria automação). O Noctua exporta a automação atual no formato de importação (sem caminhos, ids ou segredos, RN-A13) e a entrega ao Claude como dado; o Claude devolve o arquivo completo e atualizado, mudando só o que foi pedido. Vale tudo o que vale na criação (RN-I01 a RN-I07): sem ferramentas, revisão antes de aplicar, privilégio mínimo e caminhos validados.
- **RN-I11.** A edição mantém o nome (renomear continua no editor) e uma única automação no arquivo. Ao confirmar, a proposta é aplicada como "substituir" (RN-A15): a automação ganha nova versão, volta a **rascunho** para ser revisada e ativada de novo, e o histórico é mantido. Espaços de trabalho que a automação já usa continuam ligados sem pedir o caminho de novo; só espaços novos pedem caminho. Se algo falha depois de aplicar, nada é apagado.
- **RN-I12.** Em vez de digitar um caminho, a pessoa escolhe uma pasta dos **espaços de trabalho** cadastrados, ao criar ou ao editar. Há duas entradas: o seletor da conversa, que anexa a pasta (ela segue com todas as mensagens e o Claude a usa em vez de perguntar), e o pedido de caminho do próprio Claude, que oferece a lista antes do campo de texto. A escolha passa pela mesma validação da RN-I04; só aparecem espaços cuja pasta existe, e um pedido de repositório lista só repositórios.
- **RN-I13.** O assistente cria e edita **etapas HTTP, HTTP com polling e HTTP com callback** ([[Etapas HTTP]], RN-H16 a RN-H44). Ele recebe só os **nomes** dos segredos cadastrados e os hosts de rede interna liberados (nunca valores) e escreve credenciais sempre como `{segredos.NOME}`. A proposta é recusada e devolvida ao Claude se citar um segredo que não existe, trouxer credencial escrita em URL, header sensível, parâmetro ou body, ou uma etapa Http sem o objeto `http`. Na etapa HttpPolling, a recusa vale para a requisição inicial e para a consulta, e também quando falta o objeto `polling`, a consulta (`poll`) ou a condição de sucesso, quando uma condição não é do tipo Field, ou quando `{requisicao.*}` aparece sem requisição inicial (ou nela). Se a pessoa não disse qual campo e valor indicam que o trabalho terminou, o assistente pergunta em vez de inventar. Ao editar, o bloco `polling` é preservado. Na etapa HttpCallback, a recusa vale para a requisição e para o segredo do remetente (nome exato do cofre), e também quando falta o objeto `callback` ou a requisição, quando o prazo passa de 30 dias, quando uma condição de falha não é do tipo Field ou lê campo não declarado, ou quando `{callback.*}` aparece fora da requisição de callback. O assistente recebe só se a URL pública está configurada (nunca a URL) e avisa, quando não está, que serviços externos não alcançam o endereço local; ele recomenda validar o remetente e prefere o polling quando o serviço tem endpoint de consulta. Ao editar, o bloco `callback` é preservado; token, hash e URL pública nunca entram no arquivo. Host interno fora da allowlist não bloqueia a proposta: a análise avisa e a execução falha até a pessoa liberar o host (RN-H11). Como qualquer proposta, vira rascunho (RN-I08) e a pessoa revisa URL, headers e body no resumo antes de criar.

Relacionado: [[Automações]], [[Permissões e segurança]], [[Modelos de LLM]], [[ADR-10 Assistente de automações sem estado e sem ferramentas]]
