# frontend-realtime Specification

## Purpose
Mantém a interface atualizada sem recarregar, por uma única conexão com o hub da instância, e mostra o estado do Claude Code e da fila.

## Requirements

### Requirement: Conexão única com o hub
O sistema SHALL abrir uma única conexão com `/hubs/noctua` autenticada com o token local, enquanto houver token, e reconectar automaticamente após queda.

#### Scenario: Queda e retorno
- **WHEN** a conexão cai e é restabelecida
- **THEN** as telas abertas recarregam seus dados pela API e passam a receber eventos de novo

#### Scenario: Token rotacionado
- **WHEN** o usuário gera novo token e a conexão antiga é encerrada pela instância
- **THEN** o usuário volta a `/setup`

### Requirement: Indicação de conexão
O sistema SHALL indicar discretamente quando a conexão com a instância está perdida ou em reconexão.

#### Scenario: Instância parada
- **WHEN** a instância deixa de responder
- **THEN** a interface mostra "Reconectando…" sem apagar o que já está na tela

### Requirement: Estado da instância no menu
O sistema SHALL mostrar no rodapé do menu o status do Claude Code (instalado, autenticado, indisponível) e da fila ("Fila: 1 rodando", "ociosa"), atualizado por `QueueStatusChanged`.

#### Scenario: Execução inicia
- **WHEN** uma execução começa
- **THEN** o rodapé mostra a fila com 1 em execução sem ação do usuário

#### Scenario: Claude não autenticado
- **WHEN** o status informa que o Claude não está autenticado
- **THEN** o rodapé indica o problema com atalho para Configurações
