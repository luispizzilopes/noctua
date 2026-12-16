## Why

Cada etapa escolhe seu modelo para equilibrar custo e qualidade (pesquisa no rápido, código no profundo). Sem perfis reutilizáveis, o usuário repetiria modelo, esforço e turnos em toda etapa e não teria troca automática para um reserva quando o principal estiver indisponível (RN-M01 a RN-M05, RN-M08).

## What Changes

- Agregado `ModelProfile`: nome único, provedor (fixo "anthropic" na versão inicial, campo preparado para expansão — RN-M08), modelo, nível de esforço opcional, limite de turnos por etapa e modelo reserva opcional.
- Perfis iniciais "Rápido", "Equilibrado" (padrão da instância) e "Profundo" criados na configuração inicial.
- Perfil padrão da instância em `InstanceSettings` e serviço de resolução com precedência etapa → automação → padrão (RN-M02), reserva (RN-M04) e aviso de modelo inexistente (RN-M05).
- CRUD pela API, com exclusão protegida quando o perfil está em uso ou é o padrão.

## Capabilities

### New Capabilities
- `model-profiles`: perfis de modelo reutilizáveis, perfil padrão, precedência e modelo reserva.

### Modified Capabilities
(nenhuma)

## Impact

- Domain/Application: módulo `ModelProfile`, serviço `ModelProfileResolver`, `IModelProfileUsageChecker`.
- API: `ModelProfileController`.
- Migration `AddModelProfiles`. Depende de `add-claude-code-runner` (teste de modelo e sugestões).
