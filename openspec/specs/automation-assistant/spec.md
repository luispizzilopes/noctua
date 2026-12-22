# automation-assistant Specification

## Purpose
Permite descrever uma automação em linguagem natural e recebê-la pronta pelo Claude Code do próprio usuário, com perguntas quando faltar informação, revisão antes de criar e criação sempre como rascunho.

## Requirements

### Requirement: Conversa sem estado no servidor
O sistema SHALL receber, a cada mensagem, o histórico da conversa e a nova mensagem do usuário, chamar o Claude Code e devolver uma resposta, sem guardar a conversa no servidor; o histórico SHALL ter limite de mensagens e de tamanho, e a resposta SHALL respeitar um tempo máximo (RN-I01).

#### Scenario: Primeira mensagem
- **WHEN** o usuário envia "procurar macbook abaixo de 5000 a cada hora e salvar em Downloads" sem histórico
- **THEN** a resposta é uma pergunta de esclarecimento ou uma proposta, e nada é gravado

#### Scenario: Conversa longa demais
- **WHEN** o histórico passa do limite de mensagens
- **THEN** a resposta é 400 pedindo para começar uma nova conversa

#### Scenario: Claude indisponível
- **WHEN** o Claude Code não está instalado ou autenticado
- **THEN** a resposta é 409 com a mensagem do estado do Claude e nenhuma chamada é feita

### Requirement: Resposta tipada
O sistema SHALL exigir do Claude uma resposta em JSON de um dos tipos `question` (pergunta, com sugestões de resposta opcionais e pedidos de caminho) ou `proposal` (mensagem e proposta de automação), e SHALL tratar resposta fora desse formato como erro tentando corrigir uma vez antes de informar o usuário (RN-I02).

#### Scenario: Pergunta
- **WHEN** a descrição não diz a frequência
- **THEN** a resposta é do tipo `question` perguntando a frequência

#### Scenario: Resposta malformada
- **WHEN** o Claude devolve texto que não é JSON válido
- **THEN** o sistema pede uma correção ao Claude uma vez e, se falhar de novo, responde 502 com mensagem em português

### Requirement: Pedir caminhos em vez de inventar
O sistema SHALL instruir o Claude a nunca presumir caminhos de arquivos ou repositórios; quando a automação precisar de um, o Claude SHALL devolver um pedido de caminho com chave, descrição e o tipo esperado (pasta ou repositório) (RN-I03).

#### Scenario: Repositório necessário
- **WHEN** o usuário pede para corrigir bugs no repositório "archdraw" sem dizer onde fica
- **THEN** a resposta pede o caminho do repositório, com a chave `archdraw`, tipo repositório

### Requirement: Validação dos caminhos informados
O sistema SHALL validar cada caminho informado pelo usuário (existe, é pasta ou repositório git do tipo esperado, não é pasta sensível) e devolver ao Claude apenas fatos: tipo, nome, branch padrão e nomes de arquivos de projeto reconhecidos; o conteúdo da pasta SHALL NOT ser lido nem enviado (RN-I04, RN-P01).

#### Scenario: Repositório válido
- **WHEN** o usuário informa o caminho de um repositório git
- **THEN** o Claude recebe "repositório git, branch padrão main, arquivos: package.json" e segue a conversa

#### Scenario: Pasta sensível
- **WHEN** o usuário informa a pasta pessoal ou uma pasta de chaves
- **THEN** o caminho é recusado com o motivo e o Claude é informado de que o caminho não serve

#### Scenario: Caminho inexistente
- **WHEN** o caminho não existe
- **THEN** o usuário recebe a mensagem de erro e pode informar outro

### Requirement: Claude sem acesso ao disco durante a conversa
O sistema SHALL executar o Claude da conversa sem ferramentas, sem servidores MCP e em uma pasta temporária vazia, para que a geração da proposta não leia nem altere nada na máquina (RN-I05).

#### Scenario: Sem ferramentas
- **WHEN** o Claude é invocado para a conversa
- **THEN** todas as ferramentas estão negadas e a pasta de trabalho é temporária e vazia

### Requirement: Proposta no formato de importação
O sistema SHALL receber a proposta no formato de importação, aplicar a mesma análise e as mesmas regras de validação da importação e devolver o resumo para revisão com etapas, instruções completas, permissões, comandos, sites, integrações, pendências e avisos (RN-I06, RN-A14).

#### Scenario: Proposta válida
- **WHEN** o Claude devolve uma proposta válida
- **THEN** a resposta traz a proposta e o resumo de revisão, com as pendências de espaço de trabalho ligadas aos caminhos já informados

#### Scenario: Proposta inválida
- **WHEN** a proposta tem um ciclo no fluxo ou uma chave de etapa inválida
- **THEN** os erros são devolvidos ao Claude para corrigir, até duas vezes; persistindo, o usuário recebe a mensagem de que não foi possível montar a automação

### Requirement: Privilégio mínimo
O sistema SHALL orientar o Claude e SHALL recusar propostas que liguem o modo "sem restrições", que liberem envio de código sem o usuário ter pedido PR, que tragam valores de segredos ou que usem caminhos absolutos fora dos informados (RN-I07, RN-P04).

#### Scenario: Modo sem restrições
- **WHEN** a proposta liga o modo "sem restrições" em uma etapa
- **THEN** a proposta é recusada e o Claude é solicitado a refazer sem esse modo

#### Scenario: Segredo no texto
- **WHEN** uma instrução contém um token ou chave
- **THEN** a proposta é recusada e o Claude é orientado a usar uma pendência de segredo

### Requirement: Criação como rascunho
O sistema SHALL, ao confirmar uma proposta revisada, criar a automação como rascunho, cadastrar ou reaproveitar os espaços de trabalho pelos caminhos validados, resolver as pendências correspondentes e devolver a automação; o sistema SHALL NOT ativar a automação (RN-I08, RN-A05).

#### Scenario: Confirmar
- **WHEN** o usuário confirma uma proposta com um repositório informado
- **THEN** a automação é criada como rascunho, o espaço de trabalho do repositório existe e a pendência dele está resolvida

#### Scenario: Nome já existente
- **WHEN** já existe uma automação com o mesmo nome
- **THEN** a criação oferece criar uma cópia com novo nome e nunca substitui a existente

#### Scenario: Caminho deixou de existir
- **WHEN** entre a revisão e a confirmação o caminho some
- **THEN** a criação é recusada com a mensagem e nada é criado

### Requirement: Uso do Claude e cancelamento
O sistema SHALL usar o perfil de modelo padrão, contar o consumo no uso da conta, permitir cancelar uma resposta em andamento e SHALL NOT disparar execuções de automação durante a conversa (RN-I09).

#### Scenario: Cancelar
- **WHEN** o usuário cancela uma resposta em andamento
- **THEN** o processo do Claude é encerrado e nada é criado
