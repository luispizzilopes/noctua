## MODIFIED Requirements

### Requirement: Conversa sem estado no servidor
O sistema SHALL receber, a cada mensagem, o identificador da conversa gravada (ou criar uma conversa na primeira mensagem) e o texto novo do usuário, montar o histórico a partir do que está gravado, chamar o Claude Code e devolver uma resposta, gravando a mensagem e a resposta juntas; o histórico SHALL ter limite de mensagens e de tamanho, e a resposta SHALL respeitar um tempo máximo (RN-I01, RN-I14).

#### Scenario: Primeira mensagem
- **WHEN** o usuário envia "procurar macbook abaixo de 5000 a cada hora e salvar em Downloads" sem conversa
- **THEN** uma conversa é criada, e a resposta é uma pergunta de esclarecimento ou uma proposta, gravadas na conversa

#### Scenario: Conversa longa demais
- **WHEN** a conversa gravada passa do limite de mensagens
- **THEN** a resposta é 400 pedindo para começar uma nova conversa

#### Scenario: Claude indisponível
- **WHEN** o Claude Code não está instalado ou autenticado
- **THEN** a resposta é 409 com a mensagem do estado do Claude, nenhuma chamada é feita e nada é gravado

### Requirement: Criação como rascunho
O sistema SHALL, ao confirmar uma proposta revisada de uma conversa, criar a automação como rascunho (ou aplicar a edição na automação-alvo), cadastrar ou reaproveitar os espaços de trabalho pelos caminhos validados, resolver as pendências correspondentes e devolver a automação; a confirmação SHALL valer uma única vez por proposta e o sistema SHALL NOT ativar a automação (RN-I08, RN-A05, RN-I17).

#### Scenario: Confirmar
- **WHEN** o usuário confirma uma proposta com um repositório informado
- **THEN** a automação é criada como rascunho, o espaço de trabalho do repositório existe, a pendência dele está resolvida e a proposta fica aplicada

#### Scenario: Nome já existente
- **WHEN** já existe uma automação com o mesmo nome
- **THEN** a criação oferece criar uma cópia com novo nome e nunca substitui a existente

#### Scenario: Caminho deixou de existir
- **WHEN** entre a revisão e a confirmação o caminho some
- **THEN** a criação é recusada com a mensagem, nada é criado e a proposta continua pendente

#### Scenario: Proposta já aplicada
- **WHEN** a confirmação chega para uma proposta já aplicada
- **THEN** a resposta é 409 e nada é criado nem alterado
