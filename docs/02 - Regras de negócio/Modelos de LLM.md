---
tags: [noctua, regras]
prefixo: RN-M
---
# Modelos de LLM

Cada etapa escolhe seu próprio modelo; assim uma pesquisa pode usar um modelo rápido e a implementação de código o modelo mais capaz.

- **RN-M01.** O usuário cria **perfis de modelo** reutilizáveis. Cada perfil tem nome, modelo, nível de esforço ou raciocínio (quando o modelo suportar) e limite de turnos por etapa.
- **RN-M02.** A instância tem um perfil padrão. Precedência: perfil da etapa → perfil da automação → perfil padrão da instância.
- **RN-M03.** A lista de modelos disponíveis vem do que o Claude Code do usuário aceita no momento. O sistema não mantém uma lista fixa.
- **RN-M04.** Cada perfil pode ter um **modelo reserva**, usado automaticamente quando o principal estiver indisponível ou com limite atingido. A troca fica registrada na execução.
- **RN-M05.** Se um perfil apontar para um modelo que deixou de existir, as automações continuam ativas, usam o reserva (ou o padrão) e geram um aviso.
- **RN-M06.** Toda execução registra, por etapa, o modelo efetivamente usado, a duração e o consumo informado pelo Claude Code (tokens e, com chave de API, custo estimado).
- **RN-M07.** A forma de acesso é da instância, não da etapa: **conta do Claude Code** ou **chave de API**. O sistema só indica qual está em uso e se está funcionando. Ver [[Viabilidade e uso da assinatura]].
- **RN-M08.** Outros provedores além da Anthropic ficam fora do escopo inicial, mas o perfil de modelo deve permitir essa expansão.

## Perfis de exemplo
| Perfil | Uso típico |
| --- | --- |
| Rápido | Pesquisas, coleta, resumos |
| Profundo | Planejamento e implementação de código |
| Equilibrado (padrão) | Demais etapas |
