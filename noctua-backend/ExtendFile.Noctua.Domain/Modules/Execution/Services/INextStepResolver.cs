using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>Decide o próximo passo depois de uma etapa, olhando o grafo da versão e o resultado (a versão completa é de add-cascade-flow).</summary>
public interface INextStepResolver
{
    NextAction Resolve(AutomationDocument definition, Run run);
}
