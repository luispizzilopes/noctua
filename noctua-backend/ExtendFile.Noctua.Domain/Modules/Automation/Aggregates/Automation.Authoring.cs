using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

public partial class Automation
{
    /// <summary>
    /// Cria uma automação como Rascunho (RN-A01). Salva mesmo incompleta (sem gatilho, sem destino…): o que falta para
    /// ativar sai de <see cref="GetActivationProblems"/>. Só erros de forma e de grafo impedem salvar.
    /// </summary>
    /// <param name="id">Identidade pré-definida (importação em pacote, em que um gatilho encadeado aponta para outra automação do mesmo arquivo).</param>
    public static ErrorOr<Automation> Create(AutomationDocument document, AuthoringRules rules, Guid? id = null)
    {
        var automation = new Automation { Id = id ?? Guid.NewGuid(), CreatedAtUtc = rules.NowUtc };
        var applied = automation.Apply(document, rules);
        return applied.IsError ? applied.Errors : automation;
    }

    /// <summary>Substitui a definição pelo documento inteiro; todos os problemas voltam de uma vez e nada muda se houver algum.</summary>
    public ErrorOr<Success> Update(AutomationDocument document, AuthoringRules rules)
        => IsArchivedOrDeleted() ? AutomationErrors.Archived : Apply(document, rules);

    private sealed record SettingsSpec(
        TaskCreationMode TaskCreationMode, MissedRunPolicy MissedRunPolicy, OverlapPolicy OverlapPolicy, AutomationPriority Priority,
        int? ApprovalDeadlineHours, int? MaxRunsPerDay, decimal? MaxCostPerMonth, bool CreateTaskWhenNoAction,
        IReadOnlyList<EntryColumnDocument> EntryColumns, ItemSourceDocument? ItemSource);

    private ErrorOr<Success> Apply(AutomationDocument document, AuthoringRules rules)
    {
        var errors = new List<Error>();

        var name = document.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > Defaults.NameMaxLength)
            errors.Add(AutomationErrors.Invalid("name", $"O nome é obrigatório e deve ter no máximo {Defaults.NameMaxLength} caracteres."));

        var description = string.IsNullOrWhiteSpace(document.Description) ? null : document.Description.Trim();
        if (description is { Length: > Defaults.DescriptionMaxLength })
            errors.Add(AutomationErrors.Invalid("description", $"A descrição deve ter no máximo {Defaults.DescriptionMaxLength} caracteres."));

        var tags = ValidateTags(document.Tags, rules, errors);
        var variables = ValidateVariables(document.Variables, errors);

        var destination = document.Destination;
        if (destination is not null && (!Enum.IsDefined(destination.Kind) || destination.Id == Guid.Empty))
            errors.Add(AutomationErrors.Invalid("destination", "O destino é inválido."));

        var settings = ValidateSettings(document.Settings, destination, rules, errors);
        var steps = ValidateSteps(document.Steps, rules, errors, out var renamedKeys);
        ValidateItemSource(settings.ItemSource, document.Steps, errors);
        var triggers = ValidateTriggers(document.Triggers, name, rules, errors);

        if (errors.Count > 0)
            return errors;

        Name = name;
        Description = description;
        Variables = variables;
        ModelProfileId = document.ModelProfileId;
        DestinationKind = destination?.Kind;
        DestinationId = destination?.Id;
        TaskCreationMode = settings.TaskCreationMode;
        MissedRunPolicy = settings.MissedRunPolicy;
        OverlapPolicy = settings.OverlapPolicy;
        Priority = settings.Priority;
        ApprovalDeadlineHours = settings.ApprovalDeadlineHours;
        MaxRunsPerDay = settings.MaxRunsPerDay;
        MaxCostPerMonth = settings.MaxCostPerMonth;
        CreateTaskWhenNoAction = settings.CreateTaskWhenNoAction;
        ItemSourceStepKey = settings.ItemSource?.StepKey;
        ItemSourceField = settings.ItemSource?.Field;
        ReplaceTags(tags);
        ReplaceEntryColumns(settings.EntryColumns);
        ReplaceSteps(steps);
        ReplaceTriggers(triggers);
        PrunePendencies(renamedKeys);

        UpdatedAtUtc = rules.NowUtc;
        return Result.Success;
    }

    // ---------- campos simples

    /// <summary>Normaliza pelo <see cref="TagName"/> (sem diferenciar caixa, a primeira grafia vence) e liga cada nome à etiqueta cadastrada ou, na falta, à que a própria automação já tem.</summary>
    private List<Tag> ValidateTags(IReadOnlyList<string>? tags, AuthoringRules rules, List<Error> errors)
    {
        var names = new List<TagName>();
        foreach (var raw in tags ?? [])
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var name = TagName.Create(raw);
            if (name.IsError)
            {
                errors.Add(AutomationErrors.Invalid("tags", $"Use no máximo {Defaults.MaxTags} etiquetas, cada uma com até {TagName.MaxLength} caracteres."));
                return [];
            }

            if (names.All(n => n.Normalized != name.Value.Normalized))
                names.Add(name.Value);
        }

        if (names.Count > Defaults.MaxTags)
            errors.Add(AutomationErrors.Invalid("tags", $"Use no máximo {Defaults.MaxTags} etiquetas, cada uma com até {TagName.MaxLength} caracteres."));

        return names
            .Select(n => rules.Tags is not null && rules.Tags.TryGetValue(n.Normalized, out var known) ? known
                : _tags.Select(t => t.Tag).FirstOrDefault(t => t.NormalizedName == n.Normalized) ?? Tag.Create(n, rules.NowUtc))
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<Variable> ValidateVariables(IReadOnlyList<VariableDocument>? documents, List<Error> errors)
    {
        var list = documents ?? [];
        if (list.Count > Defaults.MaxVariables)
            errors.Add(AutomationErrors.Invalid("variables", $"Use no máximo {Defaults.MaxVariables} variáveis."));

        var result = new List<Variable>();
        for (var i = 0; i < list.Count && i < Defaults.MaxVariables; i++)
        {
            var created = Variable.Create(list[i].Name, list[i].DefaultValue, list[i].Description, $"variables[{i}]");
            if (created.IsError)
            {
                errors.AddRange(created.Errors);
                continue;
            }

            if (result.Any(v => v.Name == created.Value.Name))
                errors.Add(AutomationErrors.Invalid($"variables[{i}].name", $"A variável \"{created.Value.Name}\" está repetida."));
            else
                result.Add(created.Value);
        }

        return result;
    }

    private static SettingsSpec ValidateSettings(SettingsDocument? document, DestinationRef? destination, AuthoringRules rules, List<Error> errors)
    {
        document ??= new SettingsDocument();
        var mode = document.TaskCreationMode ?? Defaults.DefaultTaskCreationMode;
        var missed = document.MissedRunPolicy ?? Defaults.DefaultMissedRunPolicy;
        var overlap = document.OverlapPolicy ?? Defaults.DefaultOverlapPolicy;
        var priority = document.Priority ?? Defaults.DefaultPriority;

        if (!Enum.IsDefined(mode))
            errors.Add(AutomationErrors.Invalid("settings.taskCreationMode", "O modo de criação de tarefas é inválido."));
        if (!Enum.IsDefined(missed))
            errors.Add(AutomationErrors.Invalid("settings.missedRunPolicy", "A política de horários perdidos é inválida."));
        if (!Enum.IsDefined(overlap))
            errors.Add(AutomationErrors.Invalid("settings.overlapPolicy", "A política de sobreposição é inválida."));
        if (!Enum.IsDefined(priority))
            errors.Add(AutomationErrors.Invalid("settings.priority", "A prioridade é inválida."));

        if (document.ApprovalDeadlineHours is { } hours
            && hours is < Settings.Constants.SettingsRanges.ApprovalDeadlineHoursMin or > Settings.Constants.SettingsRanges.ApprovalDeadlineHoursMax)
            errors.Add(AutomationErrors.Invalid("settings.approvalDeadlineHours",
                $"O prazo de aprovação deve estar entre {Settings.Constants.SettingsRanges.ApprovalDeadlineHoursMin} hora e 30 dias."));
        if (document.MaxRunsPerDay is < 1)
            errors.Add(AutomationErrors.Invalid("settings.maxRunsPerDay", "O máximo de execuções por dia deve ser de pelo menos 1."));
        if (document.MaxCostPerMonth is <= 0)
            errors.Add(AutomationErrors.Invalid("settings.maxCostPerMonth", "O custo máximo por mês deve ser maior que zero."));

        var entryColumns = (document.EntryColumns ?? []).ToList();
        for (var i = 0; i < entryColumns.Count; i++)
        {
            var path = $"settings.entryColumns[{i}]";
            var entry = entryColumns[i];
            if (!Enum.IsDefined(entry.State))
                errors.Add(AutomationErrors.Invalid($"{path}.state", "O estado da execução é inválido."));
            else if (entryColumns.Take(i).Any(e => e.State == entry.State))
                errors.Add(AutomationErrors.Invalid($"{path}.state", "Já existe uma coluna de entrada para esse estado."));

            if (destination is null || !rules.Destinations.TryGetValue(destination.Id, out var info))
                errors.Add(AutomationErrors.Invalid($"{path}.columnId", "Defina um quadro de destino existente para escolher colunas de entrada."));
            else if (info.Kind != Enums.DestinationKind.Board)
                errors.Add(AutomationErrors.Invalid($"{path}.columnId", "Colunas de entrada só se aplicam a quadros."));
            else if (!info.ColumnIds.Contains(entry.ColumnId))
                errors.Add(AutomationErrors.Invalid($"{path}.columnId", $"A coluna não pertence ao quadro de destino \"{info.Name}\"."));
        }

        return new SettingsSpec(mode, missed, overlap, priority, document.ApprovalDeadlineHours, document.MaxRunsPerDay,
            document.MaxCostPerMonth, document.CreateTaskWhenNoAction ?? false, entryColumns, document.ItemSource is { } source ? Normalize(source) : null);
    }

    private static ItemSourceDocument Normalize(ItemSourceDocument source)
        => new(source.StepKey?.Trim() ?? string.Empty, source.Field?.Trim() ?? string.Empty);

    /// <summary>A fonte dos itens (RN-K03) é uma etapa da automação e um campo de lista que ela retorna.</summary>
    private static void ValidateItemSource(ItemSourceDocument? source, IReadOnlyList<StepDocument>? steps, List<Error> errors)
    {
        if (source is null)
            return;

        var step = (steps ?? []).FirstOrDefault(s => s.Key == source.StepKey);
        if (step is null)
        {
            errors.Add(AutomationErrors.Invalid("settings.itemSource.stepKey", $"A etapa \"{source.StepKey}\" não existe na automação."));
            return;
        }

        var fields = step.ReturnFields ?? ActionTypeCatalog.Get(step.ActionType).ReturnFields;
        var field = fields.FirstOrDefault(f => f.Name == source.Field);
        if (field is null)
            errors.Add(AutomationErrors.Invalid("settings.itemSource.field", $"A etapa \"{step.Name}\" não define o campo \"{source.Field}\"."));
        else if (field.Type is not (ReturnFieldType.TextList or ReturnFieldType.ObjectList))
            errors.Add(AutomationErrors.Invalid("settings.itemSource.field", $"O campo \"{field.Name}\" não é uma lista, então não pode gerar uma tarefa por item."));
    }

    // ---------- etapas

    private List<(Guid Id, StepSpec Spec, IReadOnlyList<LinkDocument> Links)> ValidateSteps(
        IReadOnlyList<StepDocument>? documents, AuthoringRules rules, List<Error> errors, out IReadOnlyDictionary<string, string> renamedKeys)
    {
        var list = documents ?? [];
        var result = new List<(Guid, StepSpec, IReadOnlyList<LinkDocument>)>();
        renamedKeys = new Dictionary<string, string>();

        if (list.Count > Defaults.MaxSteps)
        {
            errors.Add(AutomationErrors.Invalid("steps", $"Uma automação pode ter no máximo {Defaults.MaxSteps} etapas."));
            return result;
        }

        var existing = _steps.ToDictionary(s => s.Id);

        // Renomear a chave de uma etapa existente leva junto as referências nas demais instruções (RN-S02).
        var renames = new Dictionary<string, string>();
        foreach (var document in list)
        {
            if (document.Id is { } id && existing.TryGetValue(id, out var current)
                && !string.IsNullOrWhiteSpace(document.Key) && document.Key.Trim() != current.Key)
                renames[current.Key] = document.Key.Trim();
        }

        renamedKeys = renames;
        var usedIds = new HashSet<Guid>();
        var usedKeys = new HashSet<string>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < list.Count; i++)
        {
            var document = list[i];
            var path = $"steps[{i}]";

            var id = document.Id ?? Guid.NewGuid();
            if (document.Id is not null && !usedIds.Add(id))
                errors.Add(AutomationErrors.Invalid($"{path}.id", "Há duas etapas com a mesma identidade."));
            usedIds.Add(id);

            var key = document.Key?.Trim() ?? string.Empty;
            if (!Variable.IsValidName(key) || key.Length > Defaults.StepKeyMaxLength)
                errors.Add(AutomationErrors.Invalid($"{path}.key", "A chave deve começar com letra minúscula e ter só letras minúsculas, números e _."));
            else if (!usedKeys.Add(key))
                errors.Add(AutomationErrors.Invalid($"{path}.key", $"A chave \"{key}\" está repetida."));

            var name = document.Name?.Trim() ?? string.Empty;
            if (name.Length is 0 or > Defaults.StepNameMaxLength)
                errors.Add(AutomationErrors.Invalid($"{path}.name", $"O nome da etapa é obrigatório e deve ter no máximo {Defaults.StepNameMaxLength} caracteres."));
            else if (!usedNames.Add(name))
                errors.Add(AutomationErrors.Invalid($"{path}.name", $"O nome \"{name}\" está repetido."));

            var instruction = Instruction.RewriteStepKeys(document.Instruction ?? string.Empty, renames);
            if (instruction.Length > Defaults.InstructionMaxLength)
                errors.Add(AutomationErrors.Invalid($"{path}.instruction", $"A instrução deve ter no máximo {Defaults.InstructionMaxLength} caracteres."));

            if (!Enum.IsDefined(document.ActionType))
            {
                errors.Add(AutomationErrors.Invalid($"{path}.actionType", "O tipo de ação é inválido."));
                continue;
            }

            var profile = ActionTypeCatalog.Get(document.ActionType);

            var source = document.Permissions ?? profile.Permissions;
            var permissions = PermissionSet.Create(source.WriteFiles, source.DeleteFiles, source.WebAccess, source.AllowedSites,
                source.AllowedCommands, source.AllowedMcpServers, source.PushCode, $"{path}.permissions");
            if (permissions.IsError)
                errors.AddRange(permissions.Errors);

            var duration = document.MaxDurationMinutes ?? profile.MaxDurationMinutes;
            if (duration is < 1 or > Defaults.MaxStepDurationMinutes)
                errors.Add(AutomationErrors.Invalid($"{path}.maxDurationMinutes", $"O tempo máximo deve estar entre 1 minuto e {Defaults.MaxStepDurationMinutes} minutos."));

            if (document.MaxRetries is < Defaults.MaxRetriesMin or > Defaults.MaxRetriesMax)
                errors.Add(AutomationErrors.Invalid($"{path}.maxRetries", $"As novas tentativas devem estar entre {Defaults.MaxRetriesMin} e {Defaults.MaxRetriesMax}."));

            var schema = OutputSchema.Create(document.ReturnFields ?? profile.ReturnFields, $"{path}.returnFields");
            if (schema.IsError)
                errors.AddRange(schema.Errors);

            var contextFiles = ValidateContextFiles(document, path, rules, errors);

            if (document.DestinationOverride is { } over && (!Enum.IsDefined(over.Kind) || over.Id == Guid.Empty))
                errors.Add(AutomationErrors.Invalid($"{path}.destinationOverride", "O destino da etapa é inválido."));

            RepeatSettings? repeat = null;
            if (document.Repeat is { } r)
            {
                repeat = r with
                {
                    SourceStepKey = Rename(r.SourceStepKey?.Trim() ?? string.Empty, renames),
                    Field = r.Field?.Trim() ?? string.Empty,
                    EndStepKey = string.IsNullOrWhiteSpace(r.EndStepKey) ? null : Rename(r.EndStepKey.Trim(), renames)
                };
                if (repeat.SourceStepKey.Length == 0 || repeat.Field.Length == 0)
                    errors.Add(AutomationErrors.Invalid($"{path}.repeat", "Informe a etapa e o campo de lista da repetição."));
            }

            var unrestricted = ValidateUnrestricted(document, name, existing.GetValueOrDefault(id), path, errors);

            var links = (document.Links ?? []).Select(l => l with { To = Rename(l.To?.Trim() ?? string.Empty, renames) }).ToList();

            var email = ValidateStepEmail(document, instruction, path, errors);
            var http = ValidateStepHttp(document, path, errors);
            var polling = ValidateStepPolling(document, path, errors);
            var callback = ValidateStepCallback(document, path, errors);
            CheckHttpReturnFields(document.ActionType, document.ReturnFields ?? [], path, errors);

            if (permissions.IsError || schema.IsError)
                continue;

            result.Add((id, new StepSpec(key, name, instruction, document.ActionType, document.ModelProfileId, document.WorkspaceId,
                permissions.Value, duration, document.MaxRetries, schema.Value.Fields, contextFiles, document.DestinationOverride,
                document.Optional, repeat, unrestricted, i, email, http, polling, callback), links));
        }

        // Ligações e grafo: só com as etapas básicas válidas, para os caminhos não se perderem.
        if (result.Count == list.Count)
        {
            ValidateGraph(result, errors);
            ValidateHttpReferences(result, errors);
        }

        return result;
    }

    /// <summary>
    /// Só a etapa do tipo E-mail tem envio. Salva mesmo incompleta (conta ainda não escolhida, sem destinatários: isso só bloqueia
    /// a ativação), mas recusa o que nunca poderia funcionar: endereço inválido, modelo e mensagem juntos, segredo no texto.
    /// </summary>
    private static StepEmail? ValidateStepEmail(StepDocument document, string instruction, string path, List<Error> errors)
    {
        if (document.ActionType != ActionType.Email)
        {
            if (document.Email is not null)
                errors.Add(AutomationErrors.Invalid($"{path}.email", "Só etapas do tipo E-mail têm envio de e-mail."));
            return null;
        }

        var source = document.Email ?? new StepEmail(Guid.Empty, []);
        var recipients = (source.Recipients ?? [])
            .Select(r => r?.Trim() ?? string.Empty).Where(r => r.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var subject = string.IsNullOrWhiteSpace(source.Subject) ? null : source.Subject.Trim();

        if (recipients.Count > ExtendFile.Noctua.Domain.Modules.Email.Aggregates.AutomationEmail.MaxRecipients)
            errors.Add(AutomationErrors.Invalid($"{path}.email.recipients",
                $"Informe no máximo {ExtendFile.Noctua.Domain.Modules.Email.Aggregates.AutomationEmail.MaxRecipients} destinatários."));
        foreach (var recipient in recipients.Where(r => !ExtendFile.Noctua.Domain.Modules.Email.Services.EmailAddress.IsValid(r)))
            errors.Add(AutomationErrors.Invalid($"{path}.email.recipients", $"\"{recipient}\" não é um e-mail válido."));

        if (subject is { Length: > ExtendFile.Noctua.Domain.Modules.Email.Aggregates.EmailTemplate.SubjectMaxLength } || subject?.Any(c => c is '\r' or '\n') == true)
            errors.Add(AutomationErrors.Invalid($"{path}.email.subject", "O assunto deve ter uma linha e no máximo 200 caracteres."));

        if (source.TemplateId is not null && instruction.Trim().Length > 0)
            errors.Add(AutomationErrors.Invalid($"{path}.instruction", "Use um modelo ou uma mensagem escrita aqui (simples ou HTML), não os dois: deixe a mensagem em branco para usar o modelo."));

        if (SecretReferences.Extract(instruction).Count > 0)
            errors.Add(AutomationErrors.Invalid($"{path}.instruction", "Segredos não podem ir em e-mail: tire a referência {segredos.…} da mensagem."));

        var format = source.TemplateId is null && Enum.IsDefined(source.Format)
            ? source.Format
            : ExtendFile.Noctua.Domain.Modules.Email.Enums.EmailFormat.PlainText;

        return new StepEmail(source.AccountId, recipients, source.TemplateId, subject, format);
    }

    private static List<string> ValidateContextFiles(StepDocument document, string path, AuthoringRules rules, List<Error> errors)
    {
        var files = (document.ContextFiles ?? [])
            .Select(f => f?.Trim() ?? string.Empty)
            .Where(f => f.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (files.Count == 0)
            return files;

        if (files.Count > Defaults.MaxContextFiles || files.Any(f => f.Length > Defaults.ContextFileMaxLength))
            errors.Add(AutomationErrors.Invalid($"{path}.contextFiles", $"Use no máximo {Defaults.MaxContextFiles} arquivos de contexto, com caminhos de até {Defaults.ContextFileMaxLength} caracteres."));

        // Sem espaço ainda (ex.: pendência de uma importação): só dá para barrar o que sai da raiz; a ativação exige o espaço.
        if (document.WorkspaceId is not { } workspaceId)
        {
            if (files.Any(ContextFilePolicy.EscapesRelative))
                errors.Add(AutomationErrors.Invalid($"{path}.contextFiles", "Os arquivos de contexto não podem sair do espaço de trabalho."));
            return files;
        }

        // Espaço desconhecido (removido): a conferência fica para a ativação, que o recusa.
        if (rules.Workspaces.TryGetValue(workspaceId, out var workspace))
        {
            for (var i = 0; i < files.Count; i++)
            {
                if (!ContextFilePolicy.IsInside(workspace.Path, files[i]))
                    errors.Add(AutomationErrors.Invalid($"{path}.contextFiles[{i}]", $"O arquivo \"{files[i]}\" está fora do espaço de trabalho \"{workspace.Name}\"."));
            }
        }
        else if (files.Any(ContextFilePolicy.EscapesRelative))
        {
            errors.Add(AutomationErrors.Invalid($"{path}.contextFiles", "Os arquivos de contexto não podem sair do espaço de trabalho."));
        }

        return files;
    }

    private static bool ValidateUnrestricted(StepDocument document, string name, Step? existing, string path, List<Error> errors)
    {
        if (!document.Unrestricted)
            return false;

        // Já estava nesse modo: salvar o documento de novo não exige repetir a confirmação.
        if (existing is { Unrestricted: true })
            return true;

        var confirmation = document.UnrestrictedConfirmation;
        if (confirmation is not { Confirmed: true } || !string.Equals(confirmation.StepName?.Trim(), name, StringComparison.Ordinal))
        {
            errors.Add(AutomationErrors.Invalid($"{path}.unrestrictedConfirmation",
                "Para liberar o modo \"sem restrições\", confirme e digite o nome exato da etapa. A etapa continua restrita."));
            return false;
        }

        return true;
    }

    private static void ValidateGraph(List<(Guid Id, StepSpec Spec, IReadOnlyList<LinkDocument> Links)> steps, List<Error> errors)
    {
        var graph = new List<GraphStep>();
        var specByKey = steps.GroupBy(s => s.Spec.Key).ToDictionary(g => g.Key, g => g.First().Spec);
        for (var i = 0; i < steps.Count; i++)
        {
            var (_, spec, links) = steps[i];
            var graphLinks = new List<GraphLink>();

            if (links.Count > Defaults.MaxLinksPerStep)
                errors.Add(AutomationErrors.Invalid($"steps[{i}].links", $"Cada etapa pode ter no máximo {Defaults.MaxLinksPerStep} saídas."));

            for (var j = 0; j < links.Count && j < Defaults.MaxLinksPerStep; j++)
            {
                var link = links[j];
                var path = $"steps[{i}].links[{j}]";

                if (graphLinks.Any(g => g.To == link.To))
                    errors.Add(AutomationErrors.Invalid($"{path}.to", $"Já existe uma ligação dessa etapa para \"{link.To}\"."));

                if (link.Condition is { } condition)
                    errors.AddRange(condition.Validate($"{path}.condition", allowOtherwise: true));

                if (link.Timing is { } timing)
                {
                    var checkedTiming = LinkTiming.Create(timing.DelayMinutes, timing.StartAt, $"{path}.timing");
                    if (checkedTiming.IsError)
                        errors.AddRange(checkedTiming.Errors);
                }

                CheckApprovalPolicy(link, specByKey, path, errors);

                graphLinks.Add(new GraphLink(link.To, link.Condition));
            }

            graph.Add(new GraphStep(spec.Key, spec.Name, StepHttp.WithImplicitFields(spec.ActionType, spec.ReturnFields), spec.Repeat, graphLinks));
        }

        errors.AddRange(FlowGraphValidator.Validate(graph));
    }

    /// <summary>A política só vale em ligação com aprovação, e "seguir sozinha" só em destino sem efeito externo (RN-S26, RN-S27).</summary>
    private static void CheckApprovalPolicy(LinkDocument link, Dictionary<string, StepSpec> specByKey, string path, List<Error> errors)
    {
        if (link.ApprovalPolicy is not { } policy)
            return;

        if (!link.RequiresApproval)
        {
            if (!policy.IsDefault)
                errors.Add(AutomationErrors.Invalid($"{path}.approvalPolicy", "A política de aprovação só vale em ligação que exige aprovação."));
            return;
        }

        if (!specByKey.TryGetValue(link.To, out var target))
            return;

        errors.AddRange(policy.ValidateFor(target.Name, target.ActionType, target.Permissions, target.Unrestricted, $"{path}.approvalPolicy"));
    }

    // ---------- gatilhos

    private List<(Guid Id, TriggerSpec Spec)> ValidateTriggers(
        IReadOnlyList<TriggerDocument>? documents, string name, AuthoringRules rules, List<Error> errors)
    {
        var list = documents ?? [];
        var result = new List<(Guid Id, TriggerSpec Spec)>();

        if (list.Count > Defaults.MaxTriggers)
        {
            errors.Add(AutomationErrors.Invalid("triggers", $"Uma automação pode ter no máximo {Defaults.MaxTriggers} gatilhos."));
            return result;
        }

        var existing = _triggers.ToDictionary(t => t.Id);
        var usedIds = new HashSet<Guid>();

        for (var i = 0; i < list.Count; i++)
        {
            var document = list[i];
            var id = document.Id ?? Guid.NewGuid();
            if (document.Id is not null && !usedIds.Add(id))
                errors.Add(AutomationErrors.Invalid($"triggers[{i}].id", "Há dois gatilhos com a mesma identidade."));
            usedIds.Add(id);

            var previous = existing.GetValueOrDefault(id)?.Schedule.RunAtUtc;
            var spec = TriggerValidator.Validate(document, $"triggers[{i}]", rules, Id, previous);
            if (spec.IsError)
                errors.AddRange(spec.Errors);
            else
                result.Add((id, spec.Value));
        }

        // Encadeamento: o grafo das demais automações com os gatilhos novos desta (RN-S11).
        var sources = result.Select(t => t.Spec.Schedule).Where(s => s.SourceAutomationId is not null)
            .Select(s => s.SourceAutomationId!.Value).Distinct().ToList();
        if (sources.Count > 0 && errors.Count == 0)
        {
            var graph = rules.ChainGraph.Where(kv => kv.Key != Id).ToDictionary(kv => kv.Key, kv => kv.Value);
            graph[Id] = new ChainNode(string.IsNullOrWhiteSpace(name) ? Name : name, sources);
            if (ChainCycleDetector.FindCycle(graph, startAt: Id) is { } cycle)
                errors.Add(AutomationErrors.ChainCycle(cycle));
        }

        return result;
    }

    // ---------- aplicação do estado validado

    private void ReplaceTags(IReadOnlyList<Tag> tags)
    {
        _tags.RemoveAll(t => tags.All(n => n.Id != t.TagId));
        foreach (var tag in tags.Where(tag => _tags.All(t => t.TagId != tag.Id)))
            _tags.Add(new AutomationTag(tag));
    }

    private void ReplaceEntryColumns(IReadOnlyList<EntryColumnDocument> columns)
    {
        _entryColumns.Clear();
        _entryColumns.AddRange(columns.Select(c => new EntryColumn(c.State, c.ColumnId)));
    }

    private void ReplaceSteps(List<(Guid Id, StepSpec Spec, IReadOnlyList<LinkDocument> Links)> steps)
    {
        var keep = steps.Select(s => s.Id).ToHashSet();
        _steps.RemoveAll(s => !keep.Contains(s.Id));

        foreach (var (id, spec, _) in steps)
        {
            var current = _steps.FirstOrDefault(s => s.Id == id);
            if (current is null)
                _steps.Add(new Step(id, spec));
            else
                current.Apply(spec);
        }

        _steps.Sort((a, b) => a.Position.CompareTo(b.Position));

        var idByKey = steps.ToDictionary(s => s.Spec.Key, s => s.Id);
        _links.Clear();
        foreach (var (id, _, links) in steps)
        {
            for (var order = 0; order < links.Count; order++)
            {
                var link = links[order];
                var timing = link.Timing is { IsEmpty: true } ? null : link.Timing;
                _links.Add(new StepLink(id, idByKey[link.To], order, link.Condition, timing, link.RequiresApproval,
                    link.RequiresApproval ? link.ApprovalPolicy : null));
            }
        }
    }

    private void ReplaceTriggers(List<(Guid Id, TriggerSpec Spec)> triggers)
    {
        var keep = triggers.Select(t => t.Id).ToHashSet();
        _triggers.RemoveAll(t => !keep.Contains(t.Id));

        for (var i = 0; i < triggers.Count; i++)
        {
            var (id, spec) = triggers[i];
            var current = _triggers.FirstOrDefault(t => t.Id == id);
            if (current is null)
                _triggers.Add(new Trigger(id, spec, i));
            else
                current.Apply(spec, i);
        }
    }
}
