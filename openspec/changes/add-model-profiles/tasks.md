## 1. Domínio

- [ ] 1.1 Agregado `ModelProfile` (nome, provedor, modelo, esforço, turnos, reserva) e `ModelProfileErrors`; verificar com testes de reserva igual ao principal, turnos fora da faixa e provedor não suportado
- [ ] 1.2 `ModelProfileResolver` com precedência e fallback; verificar com testes cobrindo os três níveis e modelo ausente
- [ ] 1.3 `InstanceSettings.DefaultModelProfileId` e `IModelProfileUsageChecker` (implementação nula); verificar compilação e testes existentes

## 2. Persistência e semeadura

- [ ] 2.1 Configuração EF, repositório e migration `AddModelProfiles`; verificar em SQLite real
- [ ] 2.2 Semeadura dos perfis "Rápido", "Equilibrado" (padrão) e "Profundo" no `SetupInstanceUseCase`; verificar com teste de integração da configuração inicial

## 3. Casos de uso e API

- [ ] 3.1 Create/Update/Delete/List/Get e `SetDefaultModelProfileCommand` com validators; verificar 409 ao excluir o padrão e com checker falso indicando uso
- [ ] 3.2 `ModelProfileController` incluindo `GET /model-profiles/suggested-models` (delegando a `ListModelsAsync`); verificar com testes de integração usando o CLI falso
