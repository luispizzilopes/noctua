using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

public partial class Automation
{
    /// <summary>
    /// Ativa (a partir de Rascunho, Pausada ou Suspensa por erro) se tudo o que RN-A05 exige estiver em ordem. Qualquer
    /// falha impede a ativação e todos os motivos voltam de uma vez, citando a etapa ou o campo.
    /// </summary>
    public ErrorOr<Success> Activate(ActivationContext context)
        => Status is AutomationStatus.Draft or AutomationStatus.Paused or AutomationStatus.Suspended && !IsDeleted
            ? Complete(context)
            : AutomationErrors.InvalidTransition;

    /// <summary>Retoma uma automação Pausada ou Suspensa por erro, com a mesma validação da ativação.</summary>
    public ErrorOr<Success> Resume(ActivationContext context)
        => Status is AutomationStatus.Paused or AutomationStatus.Suspended && !IsDeleted
            ? Complete(context)
            : AutomationErrors.InvalidTransition;

    private ErrorOr<Success> Complete(ActivationContext context)
    {
        var problems = GetActivationProblems(context);
        if (problems.Count > 0)
            return problems;

        Status = AutomationStatus.Active;
        EverActivated = true;
        StartTriggerClocks(context.Rules.NowUtc, restart: true);   // o tempo parado não vira "execução perdida"
        UpdatedAtUtc = context.Rules.NowUtc;
        AddEvent(new ExtendFile.Noctua.Domain.Modules.Execution.Events.AutomationActivated(Id));
        return Result.Success;
    }

    /// <summary>O que falta para ativar (vazio = pronta). Não altera nada.</summary>
    /// <param name="requireTriggers">Falso na execução de teste de um Rascunho, que pode ainda não ter gatilhos (RN-A06).</param>
    public List<Error> GetActivationProblems(ActivationContext context, bool requireTriggers = true)
    {
        var errors = new List<Error>();
        var rules = context.Rules;

        // Uma automação só de etapas de e-mail e HTTP não usa o Claude Code (RN-D14, RN-H01).
        if (!context.ClaudeReady && _steps.Any(s => s.ActionType is not (ActionType.Email or ActionType.Http or ActionType.HttpPolling or ActionType.HttpCallback)))
            errors.Add(AutomationErrors.ActivationProblem("claude", context.ClaudeMessage ?? "O Claude Code não está disponível."));

        if (!context.ShellReady && _steps.Any(s => s.Permissions.CanRunCommands))
            errors.Add(AutomationErrors.ActivationProblem("shell", context.ShellMessage ?? "Falta o que os passos com comandos precisam neste sistema."));

        if (_steps.Count == 0)
            errors.Add(AutomationErrors.ActivationProblem("steps", "A automação precisa de ao menos uma etapa."));

        CheckDestination(Destination, "destination", "A automação", rules, errors, required: true);
        CheckEntryColumns(rules, errors);
        CheckItemSource(errors);
        CheckModelProfile(ModelProfileId, "modelProfileId", "A automação", context, errors);

        var variableNames = Variables.Select(v => v.Name).ToHashSet();
        var ancestors = AncestorsByStep();
        var stepKeys = _steps.ToDictionary(s => s.Key);

        foreach (var step in _steps.OrderBy(s => s.Position))
        {
            var path = $"steps[{step.Position}]";
            var label = $"A etapa \"{step.Name}\"";

            if (step.ActionType == ActionType.Email)
                CheckEmail(step, path, label, context, errors);
            else if (step.ActionType == ActionType.Http)
                CheckHttp(step, path, label, context, errors);
            else if (step.ActionType == ActionType.HttpPolling)
                CheckPolling(step, path, label, context, errors);
            else if (step.ActionType == ActionType.HttpCallback)
                CheckCallback(step, path, label, context, errors);
            else if (string.IsNullOrWhiteSpace(step.Instruction))
                errors.Add(AutomationErrors.ActivationProblem($"{path}.instruction", $"{label} está sem instrução."));

            CheckWorkspace(step, path, label, rules, errors);
            CheckDestination(step.DestinationOverride, $"{path}.destinationOverride", label, rules, errors, required: false);
            CheckModelProfile(step.ModelProfileId, $"{path}.modelProfileId", label, context, errors);
            CheckPlaceholders(step, path, label, variableNames, stepKeys, ancestors, context, errors);
        }

        foreach (var pendency in _pendencies)
            errors.Add(AutomationErrors.ActivationProblem("pendencies", $"Pendência da importação não resolvida: {pendency.Describe()}."));

        if (_triggers.Count == 0 && requireTriggers)
            errors.Add(AutomationErrors.ActivationProblem("triggers", "A automação precisa de ao menos um gatilho."));
        foreach (var trigger in _triggers.OrderBy(t => t.Position))
            errors.AddRange(TriggerValidator.CheckCoherence(trigger, $"triggers[{trigger.Position}]", rules));

        // A permissão do destino pode ter mudado depois de salvar a política de aprovação (RN-S27).
        foreach (var step in _steps.OrderBy(s => s.Position))
        {
            var links = _links.Where(l => l.FromStepId == step.Id).OrderBy(l => l.Order).ToList();
            for (var order = 0; order < links.Count; order++)
            {
                var link = links[order];
                if (!link.RequiresApproval)
                    continue;

                var target = _steps.FirstOrDefault(s => s.Id == link.ToStepId);
                if (target is null)
                    continue;

                errors.AddRange(link.ApprovalPolicy
                    .ValidateFor(target.Name, target.ActionType, target.Permissions, target.Unrestricted, $"steps[{step.Position}].links[{order}].approvalPolicy")
                    .Select(e => AutomationErrors.ActivationProblem(e.Code, e.Description)));
            }
        }

        // O grafo já foi validado ao salvar; repete aqui porque ativar é o que o torna executável.
        errors.AddRange(FlowGraphValidator.Validate(ToGraph()).Select(e => AutomationErrors.ActivationProblem(e.Code, e.Description)));

        return errors;
    }

    private static void CheckEmail(Step step, string path, string label, ActivationContext context, List<Error> errors)
    {
        var email = step.Email;
        if (email is null || email.AccountId == Guid.Empty)
            errors.Add(AutomationErrors.ActivationProblem($"{path}.email.accountId", $"{label} precisa de uma conta de e-mail."));
        else if (context.EmailAccountIds is { } accounts && !accounts.Contains(email.AccountId))
            errors.Add(AutomationErrors.ActivationProblem($"{path}.email.accountId", $"{label}: a conta de e-mail escolhida não existe mais."));

        if (email is null || email.Recipients.Count == 0)
            errors.Add(AutomationErrors.ActivationProblem($"{path}.email.recipients", $"{label} precisa de ao menos um destinatário."));

        if (email?.TemplateId is { } templateId)
        {
            if (context.EmailTemplateIds is { } templates && !templates.Contains(templateId))
                errors.Add(AutomationErrors.ActivationProblem($"{path}.email.templateId", $"{label}: o modelo de e-mail escolhido não existe mais."));
        }
        else if (string.IsNullOrWhiteSpace(step.Instruction))
            errors.Add(AutomationErrors.ActivationProblem($"{path}.instruction", $"{label} precisa de um modelo ou de uma mensagem."));
    }

    private void CheckWorkspace(Step step, string path, string label, AuthoringRules rules, List<Error> errors)
    {
        var profile = ActionTypeCatalog.Get(step.ActionType);

        if (step.WorkspaceId is not { } workspaceId)
        {
            if (step.ContextFiles.Count > 0)
                errors.Add(AutomationErrors.ActivationProblem($"{path}.workspaceId", $"{label} tem arquivos de contexto e precisa de um espaço de trabalho."));

            if (profile.RequiresRepository)
                errors.Add(AutomationErrors.ActivationProblem($"{path}.workspaceId", $"{label} é do tipo Código em repositório e precisa de um espaço de trabalho que seja repositório."));
            return;
        }

        if (!rules.Workspaces.TryGetValue(workspaceId, out var workspace) || !workspace.Available)
        {
            errors.Add(AutomationErrors.ActivationProblem($"{path}.workspaceId",
                $"{label}: espaço de trabalho indisponível" + (workspace is null ? "." : $" ({workspace.Name})." )));
            return;
        }

        if (profile.RequiresRepository && workspace.Kind != WorkspaceKind.Repository)
            errors.Add(AutomationErrors.ActivationProblem($"{path}.workspaceId",
                $"{label} é do tipo Código em repositório, mas o espaço \"{workspace.Name}\" é uma pasta, não um repositório."));
    }

    private static void CheckDestination(DestinationRef? destination, string path, string label, AuthoringRules rules, List<Error> errors, bool required)
    {
        if (destination is null)
        {
            if (required)
                errors.Add(AutomationErrors.ActivationProblem(path, "Escolha o destino dos resultados."));
            return;
        }

        if (!rules.Destinations.TryGetValue(destination.Id, out var info) || info.Kind != destination.Kind)
            errors.Add(AutomationErrors.ActivationProblem(path, $"{label}: o destino escolhido não existe mais."));
    }

    /// <summary>"Uma por item encontrado" precisa saber de onde vêm os itens: a repetição de alguma etapa ou o campo escolhido (RN-K03).</summary>
    private void CheckItemSource(List<Error> errors)
    {
        if (TaskCreationMode != TaskCreationMode.PerItem || _steps.Any(s => s.Repeat is not null) || ItemSourceStepKey is not null)
            return;

        errors.Add(AutomationErrors.ActivationProblem("settings.itemSource",
            "No modo \"uma tarefa por item encontrado\" escolha de qual etapa e campo de lista saem os itens, ou defina uma repetição por item."));
    }

    private void CheckEntryColumns(AuthoringRules rules, List<Error> errors)
    {
        if (_entryColumns.Count == 0)
            return;

        if (Destination is not { } destination || !rules.Destinations.TryGetValue(destination.Id, out var info))
            return;     // o destino ausente já foi apontado

        foreach (var entry in _entryColumns.Where(e => !info.ColumnIds.Contains(e.ColumnId)))
            errors.Add(AutomationErrors.ActivationProblem("settings.entryColumns", $"A coluna de entrada para \"{entry.State}\" não existe mais no quadro \"{info.Name}\"."));
    }

    private static void CheckModelProfile(Guid? profileId, string path, string label, ActivationContext context, List<Error> errors)
    {
        if (profileId is not { } id)
            return;

        if (!context.ModelProfiles.TryGetValue(id, out var profile))
            errors.Add(AutomationErrors.ActivationProblem(path, $"{label}: o perfil de modelo escolhido não existe mais."));
        else if (context.FailedModels.Contains(profile.Model))
            errors.Add(AutomationErrors.ActivationProblem(path, $"{label}: o último teste do modelo \"{profile.Model}\" (perfil \"{profile.Name}\") falhou."));
    }

    private static void CheckPlaceholders(
        Step step, string path, string label, HashSet<string> variableNames, Dictionary<string, Step> stepKeys,
        Dictionary<Guid, HashSet<Guid>> ancestors, ActivationContext context, List<Error> errors)
    {
        var isHttp = step is { ActionType: ActionType.Http, Http: not null } or { ActionType: ActionType.HttpPolling, Polling: not null }
            or { ActionType: ActionType.HttpCallback, Callback: not null };
        var text = step.ActionType == ActionType.HttpPolling && step.Polling is not null ? string.Join('\n', step.Polling.Texts())
            : step.ActionType == ActionType.HttpCallback && step.Callback is not null ? string.Join('\n', step.Callback.Texts())
            : isHttp ? string.Join('\n', step.Http!.Texts()) : step.Instruction;
        var field = isHttp ? "http" : "instruction";
        var instruction = new Instruction(text);

        foreach (var variable in instruction.Variables().Where(v => !variableNames.Contains(v)))
            errors.Add(AutomationErrors.ActivationProblem($"{path}.{field}", $"{label} usa a variável {{{variable}}}, que a automação não define."));

        foreach (var secret in SecretReferences.Extract(isHttp ? string.Empty : step.Instruction).Where(s => !context.SecretNames.Contains(s)))
            errors.Add(AutomationErrors.ActivationProblem($"{path}.instruction", $"{label} usa o segredo {secret}, que não existe no cofre."));

        foreach (var reference in instruction.StepReferences())
        {
            if (!stepKeys.TryGetValue(reference.StepKey, out var source))
            {
                errors.Add(AutomationErrors.ActivationProblem($"{path}.{field}", $"{label} referencia a etapa \"{reference.StepKey}\", que não existe."));
                continue;
            }

            if (!ancestors[step.Id].Contains(source.Id))
                errors.Add(AutomationErrors.ActivationProblem($"{path}.{field}", $"{label} referencia o resultado de \"{source.Name}\", que não vem antes dela no fluxo."));
            else if (reference.Field.Length > 0 && !Defaults.StandardReturnFields.Contains(reference.Field)
                                                && !(reference.Field == "itens" && source.Repeat is not null)   // lista de resultados de um bloco de repetição (RN-S19)
                                                && !(source.ActionType == ActionType.Http && StepHttp.OutputFields.Contains(reference.Field))
                                                && !(source.ActionType == ActionType.HttpPolling && StepPolling.OutputFields.Contains(reference.Field))
                                                && !(source.ActionType == ActionType.HttpCallback && StepCallback.OutputFields.Contains(reference.Field))
                                                && source.ReturnFields.All(f => f.Name != reference.Field))
                errors.Add(AutomationErrors.ActivationProblem($"{path}.{field}", $"{label} referencia o campo \"{reference.Field}\", que a etapa \"{source.Name}\" não define."));
        }
    }

    /// <summary>Para cada etapa, as etapas que vêm antes dela em algum caminho do fluxo.</summary>
    private Dictionary<Guid, HashSet<Guid>> AncestorsByStep()
    {
        var parents = _steps.ToDictionary(s => s.Id, _ => new List<Guid>());
        foreach (var link in _links)
            parents[link.ToStepId].Add(link.FromStepId);

        var result = new Dictionary<Guid, HashSet<Guid>>();
        foreach (var step in _steps)
        {
            var seen = new HashSet<Guid>();
            var stack = new Stack<Guid>(parents[step.Id]);
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (!seen.Add(id))
                    continue;
                foreach (var parent in parents[id])
                    stack.Push(parent);
            }

            result[step.Id] = seen;
        }

        return result;
    }

    private List<GraphStep> ToGraph()
    {
        var keyById = _steps.ToDictionary(s => s.Id, s => s.Key);
        return _steps.OrderBy(s => s.Position).Select(step => new GraphStep(
            step.Key, step.Name, StepHttp.WithImplicitFields(step.ActionType, step.ReturnFields), step.Repeat,
            _links.Where(l => l.FromStepId == step.Id).OrderBy(l => l.Order)
                .Select(l => new GraphLink(keyById[l.ToStepId], l.Condition)).ToList())).ToList();
    }
}
