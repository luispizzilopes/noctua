using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.Portability.Format;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Application.Modules.Portability.Services;

public sealed record PlannedProfile(
    PortableModelProfile Source, ModelProfileAggregate? Existing, ImportAction? Action, ModelProfileAggregate Target, bool IsNew)
{
    public bool Conflict => Existing is not null;
}

public sealed record PlannedBoard(PortableBoard Source, BoardAggregate? Existing, ImportAction? Action, BoardAggregate Target, bool IsNew)
{
    public bool Conflict => Existing is not null;
}

public sealed record PlannedAutomation(
    int Index,
    PortableAutomation Source,
    string FinalName,
    Guid Id,
    AutomationAggregate? Existing,
    ImportAction? Action,
    AutomationAggregate? Target,
    IReadOnlyList<PendencySpec> Pendencies,
    IReadOnlyList<string> Warnings,
    AutomationEmail? Email = null,
    bool EmailIsNew = false,
    Folder? Folder = null)
{
    public bool Conflict => Existing is not null;
    public bool IsReplace => Action == ImportAction.Replace;
}

/// <summary>Uma pasta usada pelo arquivo: a que já existe (reaproveitada pelo caminho) ou a que será criada (RN-A14).</summary>
public sealed record PlannedFolder(string Path, Folder Target, bool IsNew);

public sealed record ImportPlan(
    PortabilityFile File,
    string Hash,
    IReadOnlyList<PlannedProfile> Profiles,
    IReadOnlyList<PlannedBoard> Boards,
    IReadOnlyList<PlannedAutomation> Automations,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<PlannedFolder> Folders);

/// <summary>
/// Planeja a importação: lê e valida o arquivo com as mesmas regras do cadastro, resolve os nomes (perfis, quadros,
/// listas, automações de origem) para identificadores locais e monta as definições. Não grava nada: a análise descarta
/// o plano e a confirmação o persiste num só commit. Sem decisões (análise), conflitos de nome só são sinalizados.
/// </summary>
public partial class PortabilityImporter
{
    private const int MaxAutomations = 100;

    [GeneratedRegex(@"(?:(?<=\s)|^)(?:~|/(?:Users|home|root|var|opt|etc|tmp|mnt|srv)\b|[A-Za-z]:[\\/])[^\s""'`)]*", RegexOptions.CultureInvariant)]
    private static partial Regex AbsolutePathPattern();

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly AutomationContextFactory _contextFactory;

    public PortabilityImporter(IUnitOfWork unitOfWork, IClock clock, AutomationContextFactory contextFactory)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _contextFactory = contextFactory;
    }

    public async Task<ErrorOr<ImportPlan>> PlanAsync(byte[] content, IReadOnlyList<ImportDecision>? decisions, CancellationToken cancellationToken = default)
    {
        var read = PortabilityReader.Read(content);
        if (read.IsError)
            return read.Errors;

        var file = read.Value;
        var apply = decisions is not null;
        var errors = new List<Error>();
        var warnings = new List<string>();
        var now = _clock.UtcNow;

        var profilesInFile = file.ModelProfiles ?? [];
        var boardsInFile = file.Boards ?? [];
        var automationsInFile = file.Automations ?? [];
        if (automationsInFile.Count + profilesInFile.Count + boardsInFile.Count == 0)
            return Error.Validation("file", "O arquivo não tem automações, perfis de modelo nem quadros.");
        if (automationsInFile.Count > MaxAutomations)
            return Error.Validation("automations", $"O arquivo tem mais de {MaxAutomations} automações.");

        ImportDecision? Decision(ImportItemKind kind, string name)
            => decisions?.FirstOrDefault(d => d.Kind == kind && string.Equals(d.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));

        var profiles = await PlanProfilesAsync(profilesInFile, Decision, apply, now, errors, cancellationToken);
        var boards = await PlanBoardsAsync(boardsInFile, Decision, now, errors, cancellationToken);

        var names = new LocalNames(_unitOfWork, profiles, boards, cancellationToken);
        var folders = new FolderPlanner(_unitOfWork, now);
        var automations = await PlanAutomationsAsync(automationsInFile, Decision, apply, names, profiles, boards, folders, now, errors, warnings, cancellationToken);

        if (errors.Count > 0)
            return errors;

        return new ImportPlan(file, PortabilityReader.HashOf(content), profiles, boards, automations, warnings, folders.Planned);
    }

    // ---------- perfis de modelo

    private async Task<List<PlannedProfile>> PlanProfilesAsync(
        IReadOnlyList<PortableModelProfile> source, Func<ImportItemKind, string, ImportDecision?> decision,
        bool apply, DateTime now, List<Error> errors, CancellationToken cancellationToken)
    {
        var planned = new List<PlannedProfile>();
        var finalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < source.Count; i++)
        {
            var item = source[i];
            var path = $"modelProfiles[{i}]";
            var name = item.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
            {
                errors.Add(Error.Validation($"{path}.name", "O nome do perfil de modelo é obrigatório."));
                continue;
            }

            var existing = await _unitOfWork.ModelProfileRepository.GetByNameAsync(name, cancellationToken);
            var chosen = decision(ImportItemKind.ModelProfile, name);
            var action = existing is null ? (ImportAction?)null : chosen?.Action ?? ImportAction.UseExisting;

            var finalName = action == ImportAction.Copy ? chosen?.NewName?.Trim() ?? string.Empty : name;
            if (action == ImportAction.Copy)
            {
                if (finalName.Length == 0)
                    errors.Add(Error.Validation($"decisions.{name}", $"Informe o novo nome da cópia do perfil \"{name}\"."));
                else if (await _unitOfWork.ModelProfileRepository.ExistsByNameAsync(finalName, null, cancellationToken))
                    errors.Add(Error.Validation($"decisions.{name}", $"Já existe um perfil de modelo chamado \"{finalName}\"."));
            }

            if (!finalNames.Add(finalName) && finalName.Length > 0)
                errors.Add(Error.Validation($"{path}.name", $"O arquivo tem dois perfis de modelo chamados \"{finalName}\"."));

            // Sempre valida os dados do arquivo, mesmo quando o perfil local é reaproveitado.
            var created = ModelProfileAggregate.Create(finalName.Length == 0 ? name : finalName, item.Provider, item.Model, item.Effort, item.MaxTurns, item.FallbackModel, now);
            if (created.IsError)
            {
                errors.AddRange(created.Errors.Select(e => Error.Validation($"{path}.{e.Code}", e.Description)));
                continue;
            }

            if (existing is null || action == ImportAction.Copy)
            {
                planned.Add(new PlannedProfile(item, existing, action, created.Value, IsNew: true));
            }
            else if (action == ImportAction.Replace)
            {
                if (apply)
                {
                    var updated = existing.Update(existing.Name, item.Provider, item.Model, item.Effort, item.MaxTurns, item.FallbackModel, now);
                    if (updated.IsError)
                        errors.AddRange(updated.Errors.Select(e => Error.Validation($"{path}.{e.Code}", e.Description)));
                }

                planned.Add(new PlannedProfile(item, existing, action, existing, IsNew: false));
            }
            else
            {
                planned.Add(new PlannedProfile(item, existing, action, existing, IsNew: false));
            }
        }

        return planned;
    }

    // ---------- quadros

    private async Task<List<PlannedBoard>> PlanBoardsAsync(
        IReadOnlyList<PortableBoard> source, Func<ImportItemKind, string, ImportDecision?> decision,
        DateTime now, List<Error> errors, CancellationToken cancellationToken)
    {
        var planned = new List<PlannedBoard>();
        var finalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < source.Count; i++)
        {
            var item = source[i];
            var path = $"boards[{i}]";
            var name = item.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
            {
                errors.Add(Error.Validation($"{path}.name", "O nome do quadro é obrigatório."));
                continue;
            }

            var existing = await _unitOfWork.BoardRepository.GetByNameAsync(name, cancellationToken);
            var chosen = decision(ImportItemKind.Board, name);
            var action = existing is null ? (ImportAction?)null : chosen?.Action ?? ImportAction.UseExisting;

            if (action == ImportAction.Replace)
            {
                errors.Add(Error.Validation($"decisions.{name}", "Quadros não podem ser substituídos: reaproveite o existente ou crie uma cópia."));
                continue;
            }

            var finalName = action == ImportAction.Copy ? chosen?.NewName?.Trim() ?? string.Empty : name;
            if (action == ImportAction.Copy)
            {
                if (finalName.Length == 0)
                    errors.Add(Error.Validation($"decisions.{name}", $"Informe o novo nome da cópia do quadro \"{name}\"."));
                else if (await _unitOfWork.BoardRepository.ExistsByNameAsync(finalName, null, cancellationToken))
                    errors.Add(Error.Validation($"decisions.{name}", $"Já existe um quadro chamado \"{finalName}\"."));
            }

            if (!finalNames.Add(finalName) && finalName.Length > 0)
                errors.Add(Error.Validation($"{path}.name", $"O arquivo tem dois quadros chamados \"{finalName}\"."));

            var created = BoardAggregate.Create(finalName.Length == 0 ? name : finalName, item.Columns, now);
            if (created.IsError)
            {
                errors.AddRange(created.Errors.Select(e => Error.Validation($"{path}.{e.Code}", e.Description)));
                continue;
            }

            planned.Add(existing is not null && action == ImportAction.UseExisting
                ? new PlannedBoard(item, existing, action, existing, IsNew: false)
                : new PlannedBoard(item, existing, action, created.Value, IsNew: true));
        }

        return planned;
    }

    // ---------- automações

    private async Task<List<PlannedAutomation>> PlanAutomationsAsync(
        IReadOnlyList<PortableAutomation> source, Func<ImportItemKind, string, ImportDecision?> decision, bool apply,
        LocalNames names, List<PlannedProfile> profiles, List<PlannedBoard> boards, FolderPlanner folders, DateTime now,
        List<Error> errors, List<string> warnings, CancellationToken cancellationToken)
    {
        // 1. Nome final e identidade de cada automação; só assim os gatilhos encadeados entre elas se resolvem.
        var slots = new List<(int Index, PortableAutomation Source, string FinalName, Guid Id, AutomationAggregate? Existing, ImportAction? Action)>();
        var finalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < source.Count; i++)
        {
            var item = source[i];
            var path = $"automations[{i}]";
            var name = item.Name?.Trim() ?? string.Empty;
            if (name.Length == 0)
            {
                errors.Add(Error.Validation($"{path}.name", "O nome da automação é obrigatório."));
                continue;
            }

            var existing = await _unitOfWork.AutomationRepository.GetByNameAsync(name, cancellationToken);
            var chosen = decision(ImportItemKind.Automation, name);
            var finalName = name;
            var id = Guid.NewGuid();
            ImportAction? action = null;

            if (existing is not null && apply)
            {
                switch (chosen?.Action)
                {
                    case ImportAction.Copy:
                        action = ImportAction.Copy;
                        finalName = chosen.NewName?.Trim() ?? string.Empty;
                        if (finalName.Length == 0)
                            errors.Add(Error.Validation($"decisions.{name}", $"Informe o novo nome da cópia da automação \"{name}\"."));
                        else if (await _unitOfWork.AutomationRepository.ExistsByNameAsync(finalName, null, cancellationToken))
                            errors.Add(Error.Validation($"decisions.{name}", $"Já existe uma automação chamada \"{finalName}\"."));
                        break;
                    case ImportAction.Replace:
                        action = ImportAction.Replace;
                        id = existing.Id;
                        break;
                    default:
                        errors.Add(Error.Validation($"decisions.{name}",
                            $"Já existe uma automação chamada \"{name}\": escolha entre criar uma cópia com outro nome ou substituir."));
                        break;
                }
            }

            if (!finalNames.Add(finalName) && finalName.Length > 0)
                errors.Add(Error.Validation($"{path}.name", $"O arquivo tem duas automações chamadas \"{finalName}\"."));

            slots.Add((i, item, finalName, id, existing, action));
        }

        // Segue mesmo com erros até aqui: a pessoa vê todos os problemas do arquivo de uma vez.
        // Nomes repetidos no arquivo já foram apontados; aqui vale o primeiro de cada um.
        var idByFileName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var slot in slots)
            idByFileName.TryAdd(slot.Source.Name.Trim(), slot.Id);

        // 2. Grafo de encadeamento: o das demais automações locais mais o do arquivo (a origem pode estar no mesmo arquivo).
        var chain = new Dictionary<Guid, ChainNode>(await _unitOfWork.AutomationRepository.GetChainGraphAsync(cancellationToken));
        foreach (var slot in slots)
        {
            var sources = new List<Guid>();
            foreach (var trigger in slot.Source.Definition?.Triggers ?? [])
            {
                if (trigger.SourceAutomation is { } sourceName && await ResolveAutomationIdAsync(sourceName, idByFileName, cancellationToken) is { } sourceId)
                    sources.Add(sourceId);
            }

            chain[slot.Id] = new ChainNode(slot.FinalName, sources);
        }

        var newBoardInfos = boards.Where(b => b.IsNew).ToDictionary(b => b.Target.Id,
            b => new DestinationInfo(DestinationKind.Board, b.Target.Name, b.Target.Columns.Select(c => c.Id).ToHashSet()));

        // 3. Definição, pendências e validação de cada automação.
        var planned = new List<PlannedAutomation>();
        foreach (var slot in slots)
        {
            var path = $"automations[{slot.Index}]";
            var itemWarnings = new List<string>();
            var definition = slot.Source.Definition;
            if (definition is null)
            {
                errors.Add(Error.Validation($"{path}.definition", "A definição da automação está ausente."));
                continue;
            }

            var build = await BuildDocumentAsync(slot.FinalName, definition, slot.Source.Pendencies, slot.Existing is not null && slot.Action == ImportAction.Replace ? slot.Existing : null,
                names, idByFileName, path, itemWarnings, errors, cancellationToken);
            if (build is null)
                continue;

            var baseRules = await _contextFactory.BuildRulesAsync(build.Document, cancellationToken);
            var rules = baseRules with
            {
                Destinations = baseRules.Destinations.Concat(newBoardInfos.Where(kv => !baseRules.Destinations.ContainsKey(kv.Key))).ToDictionary(kv => kv.Key, kv => kv.Value),
                ChainGraph = chain
            };

            AutomationAggregate? target;
            ErrorOr<Success> outcome;
            if (slot.Action == ImportAction.Replace)
            {
                target = slot.Existing!;
                outcome = target.Update(build.Document, rules);
            }
            else
            {
                var created = AutomationAggregate.Create(build.Document, rules, slot.Id);
                target = created.IsError ? null : created.Value;
                outcome = created.IsError ? created.Errors : Result.Success;
            }

            if (outcome.IsError)
            {
                // Os caminhos do domínio (steps[0]…) passam a seguir a estrutura do arquivo (definition.steps[0]…).
                errors.AddRange(outcome.Errors.Select(e => e.Type == ErrorType.Validation ? Error.Validation(FilePath(path, e.Code), e.Description) : e));
                continue;
            }

            target!.SetPendencies(build.Pendencies, now);
            var email = await PlanAutomationEmailAsync(definition.Email, slot.Id, slot.Action == ImportAction.Replace, path, now, itemWarnings, errors, cancellationToken);
            var folder = await PlanFolderAsync(definition.Folder, slot.Existing, slot.Action, path, folders, itemWarnings, errors, cancellationToken);
            planned.Add(new PlannedAutomation(slot.Index, slot.Source, slot.FinalName, slot.Id, slot.Existing, slot.Action, target, build.Pendencies, itemWarnings,
                email.Rule, email.IsNew, folder));
            warnings.AddRange(itemWarnings.Select(w => $"{slot.FinalName}: {w}"));
        }

        return planned;
    }

    /// <summary>
    /// A pasta da automação importada (RN-A14, RN-A17): reaproveita a que existe pelo caminho e só planeja criar as que
    /// faltam. Automação que já existe nunca é movida pela importação: substituir ou analisar um conflito não toca na pasta.
    /// </summary>
    private async Task<Folder?> PlanFolderAsync(
        string? path, AutomationAggregate? existing, ImportAction? action, string automationPath, FolderPlanner folders,
        List<string> warnings, List<Error> errors, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        if (existing is not null && action != ImportAction.Copy)
        {
            if (action == ImportAction.Replace)
            {
                var current = existing.FolderId is { } folderId ? (await _unitOfWork.FolderRepository.GetByIdAsync(folderId, cancellationToken))?.Path : null;
                if (!string.Equals(current, path.Trim(), StringComparison.OrdinalIgnoreCase))
                    warnings.Add($"A pasta \"{path.Trim()}\" do arquivo não foi aplicada: a automação já existe e a importação não a move de pasta.");
            }

            return null;
        }

        var resolved = await folders.ResolveAsync(path, cancellationToken);
        if (resolved.IsError)
        {
            errors.Add(Error.Validation($"{automationPath}.definition.folder", resolved.FirstError.Description));
            return null;
        }

        return resolved.Value;
    }

    /// <summary>Resolve caminhos de pasta do arquivo, juntando as que existem e as que serão criadas; nada é gravado.</summary>
    private sealed class FolderPlanner
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly DateTime _now;
        private readonly Dictionary<string, PlannedFolder> _byPath = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<PlannedFolder> _planned = [];

        public FolderPlanner(IUnitOfWork unitOfWork, DateTime now)
        {
            _unitOfWork = unitOfWork;
            _now = now;
        }

        public IReadOnlyList<PlannedFolder> Planned => _planned;

        public async Task<ErrorOr<Folder>> ResolveAsync(string path, CancellationToken cancellationToken)
        {
            var parts = Folder.ParsePath(path);
            if (parts is null)
                return Error.Validation("folder", $"O caminho de pasta \"{path}\" é inválido: use até {Folder.MaxDepth} níveis separados por /, sem nomes vazios.");

            Folder? parent = null;
            var current = string.Empty;
            foreach (var part in parts)
            {
                current = current.Length == 0 ? part : current + Folder.Separator + part;
                if (!_byPath.TryGetValue(current, out var entry))
                {
                    var existing = await _unitOfWork.FolderRepository.GetByPathAsync(current, cancellationToken);
                    if (existing is not null)
                        entry = new PlannedFolder(existing.Path, existing, false);
                    else
                    {
                        // O caminho não existe, então nenhuma pasta irmã tem esse nome.
                        var created = Folder.Create(part, parent, [], _now);
                        if (created.IsError)
                            return created.Errors;
                        entry = new PlannedFolder(created.Value.Path, created.Value, true);
                    }

                    _byPath[current] = entry;
                    _planned.Add(entry);
                }

                parent = entry.Target;
            }

            return parent!;
        }
    }

    /// <summary>"name" fica na automação; o resto da definição mora em <c>definition</c> no arquivo.</summary>
    private static string FilePath(string automationPath, string domainCode)
        => domainCode == "name" ? $"{automationPath}.name" : $"{automationPath}.definition.{domainCode}";

    private sealed record Built(AutomationDocument Document, IReadOnlyList<PendencySpec> Pendencies);

    private async Task<Built?> BuildDocumentAsync(
        string finalName, PortableDefinition definition, IReadOnlyList<PortablePendency>? declared, AutomationAggregate? replacing,
        LocalNames names, IReadOnlyDictionary<string, Guid> idByFileName, string path,
        List<string> warnings, List<Error> errors, CancellationToken cancellationToken)
    {
        var modelProfileId = await ResolveProfileAsync(definition.ModelProfile, "A automação", names, warnings, cancellationToken);
        var destination = await ResolveDestinationAsync(definition.Destination, "O destino da automação", names, warnings, cancellationToken);

        var settings = definition.Settings is null ? null : new SettingsDocument(
            definition.Settings.TaskCreationMode, await ResolveEntryColumnsAsync(definition.Settings.EntryColumns, destination, names, warnings, cancellationToken),
            definition.Settings.MissedRunPolicy, definition.Settings.OverlapPolicy, definition.Settings.Priority,
            definition.Settings.ApprovalDeadlineHours, definition.Settings.MaxRunsPerDay, definition.Settings.MaxCostPerMonth,
            definition.Settings.CreateTaskWhenNoAction);

        var existingSteps = replacing?.Steps.ToDictionary(s => s.Key, s => s.Id) ?? new Dictionary<string, Guid>();
        var steps = new List<StepDocument>();
        var workspaceSteps = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var secretSteps = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var portableSteps = definition.Steps ?? [];

        for (var j = 0; j < portableSteps.Count; j++)
        {
            var step = portableSteps[j];
            var stepPath = $"{path}.definition.steps[{j}]";
            var label = $"A etapa \"{step.Name}\"";

            for (var k = 0; k < (step.ContextFiles?.Count ?? 0); k++)
            {
                var file = step.ContextFiles![k];
                if (Path.IsPathRooted(file) || file.StartsWith('~'))
                    errors.Add(Error.Validation($"{stepPath}.contextFiles[{k}]", $"O arquivo de contexto \"{file}\" não é relativo ao espaço de trabalho."));
            }

            if (!string.IsNullOrWhiteSpace(step.Workspace))
            {
                if (!workspaceSteps.TryGetValue(step.Workspace.Trim(), out var keys))
                    workspaceSteps[step.Workspace.Trim()] = keys = [];
                keys.Add(step.Key);
            }

            foreach (var secret in PortabilitySecrets.Of(step.Instruction, step.ActionType == ActionType.Http ? step.Http : null, step.ActionType == ActionType.HttpPolling ? step.Polling : null,
                         step.ActionType == ActionType.HttpCallback ? step.Callback : null))
            {
                if (!secretSteps.TryGetValue(secret, out var keys))
                    secretSteps[secret] = keys = [];
                keys.Add(step.Key);
            }

            foreach (Match match in AbsolutePathPattern().Matches(step.Instruction ?? string.Empty))
                warnings.Add($"{label} cita o caminho absoluto \"{match.Value}\" na instrução; ele não é reescrito.");

            if (step.Unrestricted)
                warnings.Add($"{label} está em modo \"sem restrições\" no arquivo. Ele não é importado: a etapa entra restrita e você confirma de novo, se quiser liberar.");

            steps.Add(new StepDocument(
                step.Key, step.Name, step.Instruction ?? string.Empty, step.ActionType,
                Id: existingSteps.TryGetValue(step.Key ?? string.Empty, out var existingId) ? existingId : null,
                ModelProfileId: await ResolveProfileAsync(step.ModelProfile, label, names, warnings, cancellationToken),
                WorkspaceId: null,
                Permissions: step.Permissions,
                MaxDurationMinutes: step.MaxDurationMinutes,
                MaxRetries: step.MaxRetries,
                ReturnFields: step.ReturnFields,
                ContextFiles: step.ContextFiles,
                DestinationOverride: await ResolveDestinationAsync(step.DestinationOverride, $"O destino da etapa \"{step.Name}\"", names, warnings, cancellationToken),
                Optional: step.Optional,
                Repeat: step.Repeat,
                Unrestricted: false,
                UnrestrictedConfirmation: null,
                Links: step.Links,
                Email: await ResolveStepEmailAsync(step, label, warnings, cancellationToken),
                Http: await ResolveStepHttpAsync(step, label, warnings, cancellationToken),
                Polling: await ResolveStepPollingAsync(step, label, warnings, cancellationToken),
                Callback: await ResolveStepCallbackAsync(step, label, warnings, cancellationToken)));
        }

        var existingTriggers = replacing?.Triggers.ToList() ?? [];
        var triggers = new List<TriggerDocument>();
        foreach (var trigger in definition.Triggers ?? [])
        {
            var schedule = trigger.Schedule;
            if (schedule is null)
            {
                errors.Add(Error.Validation($"{path}.definition.triggers", "Há um gatilho sem agenda."));
                continue;
            }

            if (schedule.Type == TriggerType.Chained)
            {
                var sourceId = trigger.SourceAutomation is null ? null : await ResolveAutomationIdAsync(trigger.SourceAutomation, idByFileName, cancellationToken);
                if (sourceId is null)
                {
                    warnings.Add($"O gatilho encadeado depois de \"{trigger.SourceAutomation}\" foi omitido: essa automação não existe aqui nem no arquivo.");
                    continue;
                }

                schedule = schedule with { SourceAutomationId = sourceId };
            }

            var reusedId = existingTriggers.FirstOrDefault(t => t.Schedule == schedule && t.StartsAtUtc == trigger.StartsAtUtc && t.EndsAtUtc == trigger.EndsAtUtc
                                                               && t.MaxRuns == trigger.MaxRuns && t.TimeZoneId == trigger.TimeZoneId)?.Id;
            if (reusedId is not null)
                existingTriggers.RemoveAll(t => t.Id == reusedId);
            triggers.Add(new TriggerDocument(schedule, reusedId, trigger.StartsAtUtc, trigger.EndsAtUtc, trigger.MaxRuns, trigger.TimeZoneId));
        }

        var pendencies = new List<PendencySpec>();
        foreach (var (key, stepKeys) in workspaceSteps)
        {
            var expects = declared?.FirstOrDefault(p => p.Kind == PendencyKind.Workspace && string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase))?.Expects;
            pendencies.Add(new PendencySpec(PendencyKind.Workspace, key, expects, stepKeys.Distinct().ToList()));
        }

        pendencies.AddRange(secretSteps.Select(kv => new PendencySpec(PendencyKind.Secret, kv.Key, null, kv.Value.Distinct().ToList())));

        var document = new AutomationDocument(
            finalName, definition.Description, definition.Tags, definition.Variables, modelProfileId, destination, settings, steps, triggers);
        return new Built(document, pendencies);
    }

    // ---------- resolução de nomes

    /// <summary>
    /// O e-mail do fim da execução, por nome. Conta ou modelo que não existem aqui não viram configuração (a conta é obrigatória e
    /// tem senha): a automação entra sem o e-mail, com aviso. Ao substituir, a configuração que já existe é atualizada.
    /// </summary>
    private async Task<(AutomationEmail? Rule, bool IsNew)> PlanAutomationEmailAsync(
        PortableAutomationEmail? email, Guid automationId, bool replacing, string path, DateTime now, List<string> warnings, List<Error> errors,
        CancellationToken cancellationToken)
    {
        if (email is null)
            return (null, false);

        var account = string.IsNullOrWhiteSpace(email.Account)
            ? null
            : await _unitOfWork.EmailAccountRepository.GetReadOnlyByNameAsync(email.Account.Trim(), cancellationToken);
        if (account is null)
        {
            warnings.Add($"O e-mail do fim da execução usa a conta \"{email.Account}\", que não existe aqui; ele não foi configurado. Cadastre a conta em E-mail e configure na aba Destino.");
            return (null, false);
        }

        Guid? templateId = null;
        if (!string.IsNullOrWhiteSpace(email.Template))
        {
            var template = await _unitOfWork.EmailTemplateRepository.GetReadOnlyByNameAsync(email.Template.Trim(), cancellationToken);
            if (template is null)
            {
                warnings.Add($"O e-mail do fim da execução usa o modelo \"{email.Template}\", que não existe aqui; ele não foi configurado.");
                return (null, false);
            }

            templateId = template.Id;
        }

        var existing = replacing ? await _unitOfWork.AutomationEmailRepository.GetByAutomationAsync(automationId, cancellationToken) : null;
        var recipients = email.Recipients ?? [];
        if (existing is not null)
        {
            var updated = existing.Update(email.Enabled, account.Id, recipients, email.SendOn, email.Subject, templateId, email.Message, now);
            if (updated.IsError)
                errors.AddRange(updated.Errors.Select(e => Error.Validation($"{path}.definition.email", e.Description)));
            return (existing, false);
        }

        var created = AutomationEmail.Create(automationId, email.Enabled, account.Id, recipients, email.SendOn, email.Subject, templateId, email.Message, now);
        if (created.IsError)
        {
            errors.AddRange(created.Errors.Select(e => Error.Validation($"{path}.definition.email", e.Description)));
            return (null, false);
        }

        return (created.Value, true);
    }

    /// <summary>Conta e modelo de e-mail pelo nome. O que não existe aqui fica em branco e bloqueia a ativação, com aviso (a senha nunca viaja).</summary>
    private async Task<StepEmail?> ResolveStepEmailAsync(PortableStep step, string label, List<string> warnings, CancellationToken cancellationToken)
    {
        if (step.ActionType != ActionType.Email)
            return null;

        var email = step.Email;
        var accountId = Guid.Empty;
        if (!string.IsNullOrWhiteSpace(email?.Account))
        {
            var account = await _unitOfWork.EmailAccountRepository.GetReadOnlyByNameAsync(email.Account.Trim(), cancellationToken);
            if (account is not null)
                accountId = account.Id;
            else
                warnings.Add($"{label} envia pela conta de e-mail \"{email.Account}\", que não existe aqui; escolha a conta antes de ativar.");
        }
        else
        {
            warnings.Add($"{label} não traz conta de e-mail; escolha a conta antes de ativar.");
        }

        Guid? templateId = null;
        if (!string.IsNullOrWhiteSpace(email?.Template))
        {
            var template = await _unitOfWork.EmailTemplateRepository.GetReadOnlyByNameAsync(email.Template.Trim(), cancellationToken);
            if (template is not null)
                templateId = template.Id;
            else
                warnings.Add($"{label} usa o modelo de e-mail \"{email.Template}\", que não existe aqui; escolha o modelo ou escreva uma mensagem antes de ativar.");
        }

        var format = templateId is null && email?.Format is { } f && Enum.IsDefined(f) ? f : EmailFormat.PlainText;
        return new StepEmail(accountId, email?.Recipients ?? [], templateId, email?.Subject, format);
    }

    /// <summary>
    /// A requisição vai como veio: segredos ficam por nome (RN-H15) e a allowlist da instância nunca é ampliada pelo arquivo (RN-H11).
    /// Avisa quando o destino é de rede interna e não está liberada aqui, o que faz a execução falhar até a pessoa liberá-lo.
    /// </summary>
    /// <summary>A definição de polling vai como veio; cada requisição passa pelo mesmo aviso de destino interno da etapa HTTP (RN-H11, RN-H15).</summary>
    private async Task<StepPolling?> ResolveStepPollingAsync(PortableStep step, string label, List<string> warnings, CancellationToken cancellationToken)
    {
        if (step.ActionType != ActionType.HttpPolling || step.Polling is not { } polling)
            return null;

        foreach (var request in new[] { polling.Initial, polling.Poll }.OfType<StepHttp>())
            await ResolveStepHttpAsync(request, label, warnings, cancellationToken);

        return polling;
    }

    /// <summary>A definição do callback vai como veio; a requisição passa pelo aviso de destino interno e o segredo do remetente segue por nome, como os demais (RN-H15, RN-H35).</summary>
    private async Task<StepCallback?> ResolveStepCallbackAsync(PortableStep step, string label, List<string> warnings, CancellationToken cancellationToken)
    {
        if (step.ActionType != ActionType.HttpCallback || step.Callback is not { } callback)
            return null;

        await ResolveStepHttpAsync(callback.Request, label, warnings, cancellationToken);
        return callback;
    }

    private async Task<StepHttp?> ResolveStepHttpAsync(PortableStep step, string label, List<string> warnings, CancellationToken cancellationToken)
    {
        if (step.ActionType != ActionType.Http)
            return null;

        return await ResolveStepHttpAsync(step.Http, label, warnings, cancellationToken);
    }

    private async Task<StepHttp?> ResolveStepHttpAsync(StepHttp? http, string label, List<string> warnings, CancellationToken cancellationToken)
    {
        if (http is null || string.IsNullOrWhiteSpace(http.Url) || http.Url.Contains('{')
            || !Uri.TryCreate(http.Url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return http;

        var host = uri.Host.Trim('[', ']');
        var internalHost = host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                           || (System.Net.IPAddress.TryParse(host, out var address) && DestinationRules.IsInternal(address));
        if (!internalHost)
            return http;

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var allowed = settings.HttpHosts.Select(h => DestinationRules.ParseAllowedHost(h).Entry).OfType<AllowedHost>();
        if (!DestinationRules.IsAllowed(allowed, host, uri.Port))
            warnings.Add($"{label} chama {host}:{uri.Port}, que é de rede interna e não está na lista de hosts permitidos desta instância: a execução falha até você liberar o host em Configurações (o arquivo não altera essa lista).");

        return http;
    }

    private async Task<Guid?> ResolveProfileAsync(string? name, string label, LocalNames names, List<string> warnings, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var id = await names.ProfileIdAsync(name.Trim());
        if (id is null)
            warnings.Add($"{label} usa o perfil de modelo \"{name}\", que não existe aqui nem no arquivo; ficou sem perfil (vale o padrão da instância).");
        return id;
    }

    private async Task<DestinationRef?> ResolveDestinationAsync(
        PortableDestination? destination, string label, LocalNames names, List<string> warnings, CancellationToken cancellationToken)
    {
        if (destination is null)
            return null;

        var id = destination.Kind == DestinationKind.Board
            ? (await names.BoardAsync(destination.Name))?.Id
            : (await _unitOfWork.TodoListRepository.FindByNameAsync(destination.Name, cancellationToken))?.Id;
        if (id is null)
        {
            warnings.Add($"{label} aponta para {(destination.Kind == DestinationKind.Board ? "o quadro" : "a lista")} \"{destination.Name}\", que não existe aqui nem no arquivo; escolha o destino antes de ativar.");
            return null;
        }

        return new DestinationRef(destination.Kind, id.Value);
    }

    private async Task<IReadOnlyList<EntryColumnDocument>?> ResolveEntryColumnsAsync(
        IReadOnlyList<PortableEntryColumn>? columns, DestinationRef? destination, LocalNames names, List<string> warnings, CancellationToken cancellationToken)
    {
        if (columns is null || columns.Count == 0)
            return [];

        var board = destination is { Kind: DestinationKind.Board } ? await names.BoardByIdAsync(destination.Id) : null;
        var result = new List<EntryColumnDocument>();
        foreach (var entry in columns)
        {
            var column = board?.Columns.FirstOrDefault(c => string.Equals(c.Name, entry.Column, StringComparison.OrdinalIgnoreCase));
            if (column is null)
                warnings.Add($"A coluna de entrada \"{entry.Column}\" (para {entry.State}) não existe no quadro de destino e foi omitida.");
            else
                result.Add(new EntryColumnDocument(entry.State, column.Id));
        }

        return result;
    }

    private async Task<Guid?> ResolveAutomationIdAsync(string name, IReadOnlyDictionary<string, Guid> idByFileName, CancellationToken cancellationToken)
        => idByFileName.TryGetValue(name.Trim(), out var inFile)
            ? inFile
            : (await _unitOfWork.AutomationRepository.GetByNameAsync(name.Trim(), cancellationToken))?.Id;

    /// <summary>Perfis e quadros por nome: primeiro os do plano (novos ou reaproveitados), depois os locais.</summary>
    private sealed class LocalNames
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IReadOnlyList<PlannedProfile> _profiles;
        private readonly IReadOnlyList<PlannedBoard> _boards;
        private readonly CancellationToken _cancellationToken;

        public LocalNames(IUnitOfWork unitOfWork, IReadOnlyList<PlannedProfile> profiles, IReadOnlyList<PlannedBoard> boards, CancellationToken cancellationToken)
        {
            _unitOfWork = unitOfWork;
            _profiles = profiles;
            _boards = boards;
            _cancellationToken = cancellationToken;
        }

        public async Task<Guid?> ProfileIdAsync(string name)
            => _profiles.FirstOrDefault(p => string.Equals(p.Source.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase))?.Target.Id
               ?? (await _unitOfWork.ModelProfileRepository.GetByNameAsync(name, _cancellationToken))?.Id;

        public async Task<BoardAggregate?> BoardAsync(string name)
            => _boards.FirstOrDefault(b => string.Equals(b.Source.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase))?.Target
               ?? await _unitOfWork.BoardRepository.GetByNameAsync(name, _cancellationToken);

        public async Task<BoardAggregate?> BoardByIdAsync(Guid id)
            => _boards.FirstOrDefault(b => b.Target.Id == id)?.Target
               ?? await _unitOfWork.BoardRepository.GetByIdAsync(id, _cancellationToken);
    }
}
