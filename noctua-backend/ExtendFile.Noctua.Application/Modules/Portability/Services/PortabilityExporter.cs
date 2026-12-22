using System.Globalization;
using System.Text;
using System.Text.Json;
using ErrorOr;
using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Modules.Portability.Format;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Application.Modules.Portability.Services;

/// <summary>
/// Gera o arquivo de exportação (RN-A12, RN-A13): identificadores viram nomes, espaços de trabalho e segredos viram
/// pendências e nada local (caminhos, segredos, ids, histórico) entra no arquivo.
/// </summary>
public class PortabilityExporter
{
    private static readonly JsonSerializerOptions WriteOptions = new(AutomationJson.Options) { WriteIndented = true };

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public PortabilityExporter(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<ExportedFile>> ExportAsync(ExportPackageRequest request, CancellationToken cancellationToken = default)
    {
        var automationIds = (request.AutomationIds ?? []).Distinct().ToList();
        var profileIds = (request.ModelProfileIds ?? []).Distinct().ToList();
        var boardIds = (request.BoardIds ?? []).Distinct().ToList();
        if (automationIds.Count + profileIds.Count + boardIds.Count == 0)
            return Error.Validation("selection", "Escolha ao menos uma automação, perfil de modelo ou quadro para exportar.");

        var automations = new List<AutomationAggregate>();
        foreach (var id in automationIds)
        {
            var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
            if (automation is null)
                return AutomationErrors.NotFound;
            automations.Add(automation);
        }

        // Dependências (perfis e quadros usados pelas automações) que já não existem são ignoradas; o que foi escolhido
        // explicitamente e não existe é 404.
        var dependencyProfileIds = new HashSet<Guid>();
        var dependencyBoardIds = new HashSet<Guid>();
        if (request.IncludeDependencies)
        {
            foreach (var document in automations.Select(a => a.ToDocument()))
            {
                foreach (var id in (document.Steps ?? []).Select(s => s.ModelProfileId).Append(document.ModelProfileId).Where(id => id is not null))
                    dependencyProfileIds.Add(id!.Value);
                foreach (var destination in (document.Steps ?? []).Select(s => s.DestinationOverride).Append(document.Destination).Where(d => d is { Kind: DestinationKind.Board }))
                    dependencyBoardIds.Add(destination!.Id);
            }
        }

        var profiles = new List<ModelProfileAggregate>();
        foreach (var id in profileIds.Concat(dependencyProfileIds.Except(profileIds)))
        {
            var profile = await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken);
            if (profile is not null)
                profiles.Add(profile);
            else if (profileIds.Contains(id))
                return ModelProfileErrors.NotFound;
        }

        var boards = new List<BoardAggregate>();
        foreach (var id in boardIds.Concat(dependencyBoardIds.Except(boardIds)))
        {
            var board = await _unitOfWork.BoardRepository.GetByIdAsync(id, cancellationToken);
            if (board is not null)
                boards.Add(board);
            else if (boardIds.Contains(id))
                return BoardErrors.NotFound;
        }

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var lookups = new Lookups(_unitOfWork, cancellationToken);
        var portable = new List<PortableAutomation>();
        foreach (var automation in automations.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase))
            portable.Add(await ToPortableAsync(automation, lookups));

        var file = new PortabilityFile(
            PortabilityFormat.CurrentVersion,
            ApplicationVersion.Current,
            settings.AuthorName,
            _clock.UtcNow,
            portable,
            profiles.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(ToPortable).ToList(),
            boards.OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
                .Select(b => new PortableBoard(b.Name, b.Columns.OrderBy(c => c.Position).Select(c => c.Name).ToList())).ToList());

        return new ExportedFile(FileNameFor(automations, profiles, boards), JsonSerializer.SerializeToUtf8Bytes(file, WriteOptions));
    }

    private static PortableModelProfile ToPortable(ModelProfileAggregate profile)
        => new(profile.Name, profile.Model, profile.Provider, profile.Effort, profile.MaxTurns, profile.FallbackModel);

    private async Task<PortableAutomation> ToPortableAsync(AutomationAggregate automation, Lookups lookups)
    {
        var document = automation.ToDocument();
        var steps = document.Steps ?? [];
        var secrets = steps.SelectMany(PortabilitySecrets.Of).Distinct().Order().ToList();

        // Espaços de trabalho: o nome vira a chave da pendência; os caminhos ficam de fora.
        var pendencies = automation.Pendencies
            .Select(p => new PortablePendency(p.Kind, p.Key, p.Expects, p.StepKeys.ToList()))
            .ToList();
        var workspaceKeyByStep = new Dictionary<string, string>();
        foreach (var pendency in pendencies.Where(p => p.Kind == PendencyKind.Workspace))
        {
            foreach (var stepKey in pendency.Steps ?? [])
                workspaceKeyByStep[stepKey] = pendency.Key;
        }

        var workspacePaths = new Dictionary<Guid, string>();
        foreach (var step in steps.Where(s => s.WorkspaceId is not null))
        {
            var workspace = await lookups.WorkspaceAsync(step.WorkspaceId!.Value);
            var key = workspace?.Name ?? $"{step.Key}-espaco-removido";
            workspaceKeyByStep[step.Key] = key;
            if (workspace is not null)
                workspacePaths[step.WorkspaceId.Value] = workspace.Path;
            Merge(pendencies, PendencyKind.Workspace, key, workspace?.Kind, step.Key);
        }

        foreach (var secret in secrets)
        {
            foreach (var step in steps.Where(s => PortabilitySecrets.Of(s).Contains(secret)))
                Merge(pendencies, PendencyKind.Secret, secret, null, step.Key);
        }

        var portableSteps = new List<PortableStep>();
        foreach (var step in steps)
        {
            portableSteps.Add(new PortableStep(
                step.Key, step.Name, step.Instruction, step.ActionType,
                ModelProfile: await lookups.ProfileNameAsync(step.ModelProfileId),
                Workspace: workspaceKeyByStep.GetValueOrDefault(step.Key),
                Permissions: step.Permissions,
                MaxDurationMinutes: step.MaxDurationMinutes,
                MaxRetries: step.MaxRetries,
                ReturnFields: step.ReturnFields,
                ContextFiles: step.ContextFiles?.Select(f => Relative(f, step.WorkspaceId is { } id ? workspacePaths.GetValueOrDefault(id) : null)).OfType<string>().ToList(),
                DestinationOverride: await lookups.DestinationAsync(step.DestinationOverride),
                Optional: step.Optional,
                Repeat: step.Repeat,
                Unrestricted: step.Unrestricted,
                Links: step.Links,
                Email: await lookups.StepEmailAsync(step.Email),
                Http: step.ActionType == ActionType.Http ? step.Http : null,
                Polling: step.ActionType == ActionType.HttpPolling ? step.Polling : null,
                Callback: step.ActionType == ActionType.HttpCallback ? step.Callback : null));
        }

        var triggers = new List<PortableTrigger>();
        foreach (var trigger in document.Triggers ?? [])
        {
            var schedule = trigger.Schedule;
            string? source = null;
            if (schedule.SourceAutomationId is { } sourceId)
            {
                source = (await lookups.AutomationAsync(sourceId))?.Name;
                if (source is null)
                    continue;       // a automação de origem não existe mais: o gatilho não faz sentido no arquivo
            }

            triggers.Add(new PortableTrigger(schedule with { SourceAutomationId = null }, source,
                trigger.StartsAtUtc, trigger.EndsAtUtc, trigger.MaxRuns, trigger.TimeZoneId));
        }

        var settings = document.Settings;
        var destination = await lookups.DestinationAsync(document.Destination);
        var entryColumns = new List<PortableEntryColumn>();
        if (document.Destination is { Kind: DestinationKind.Board } board && settings?.EntryColumns is { } columns)
        {
            var names = await lookups.ColumnNamesAsync(board.Id);
            entryColumns.AddRange(columns.Where(c => names.ContainsKey(c.ColumnId)).Select(c => new PortableEntryColumn(c.State, names[c.ColumnId])));
        }

        return new PortableAutomation(
            automation.Name,
            new PortableDefinition(
                document.Description,
                document.Tags,
                document.Variables?.Select(v => v with { DefaultValue = IsAbsolutePath(v.DefaultValue) ? null : v.DefaultValue }).ToList(),
                await lookups.ProfileNameAsync(document.ModelProfileId),
                destination,
                settings is null ? null : new PortableSettings(
                    settings.TaskCreationMode, entryColumns, settings.MissedRunPolicy, settings.OverlapPolicy, settings.Priority,
                    settings.ApprovalDeadlineHours, settings.MaxRunsPerDay, settings.MaxCostPerMonth, settings.CreateTaskWhenNoAction),
                portableSteps,
                triggers,
                await lookups.AutomationEmailAsync(automation.Id),
                await lookups.FolderPathAsync(automation.FolderId)),
            pendencies.OrderBy(p => p.Kind).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase).ToList());
    }

    private static void Merge(List<PortablePendency> pendencies, PendencyKind kind, string key, WorkspaceKind? expects, string stepKey)
    {
        var index = pendencies.FindIndex(p => p.Kind == kind && string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            pendencies.Add(new PortablePendency(kind, key, expects, [stepKey]));
            return;
        }

        var current = pendencies[index];
        var steps = (current.Steps ?? []).Contains(stepKey) ? current.Steps! : (current.Steps ?? []).Append(stepKey).ToList();
        pendencies[index] = current with { Expects = current.Expects ?? expects, Steps = steps };
    }

    /// <summary>Arquivo de contexto sempre relativo ao espaço; se não der para relativizar, não vai (nunca um caminho da máquina).</summary>
    private static string? Relative(string file, string? workspacePath)
    {
        if (!Path.IsPathRooted(file))
            return file;
        if (workspacePath is null)
            return null;

        var relative = Path.GetRelativePath(workspacePath, file);
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? null : relative.Replace('\\', '/');
    }

    private static bool IsAbsolutePath(string? value)
        => !string.IsNullOrWhiteSpace(value)
           && (Path.IsPathRooted(value) || value.StartsWith("~/", StringComparison.Ordinal) || value == "~"
               || (value.Length >= 3 && char.IsAsciiLetter(value[0]) && value[1] == ':' && value[2] is '\\' or '/'));

    private string FileNameFor(List<AutomationAggregate> automations, List<ModelProfileAggregate> profiles, List<BoardAggregate> boards)
    {
        if (automations.Count == 1 && profiles.Count == 0 && boards.Count == 0)
            return Slug(automations[0].Name) + PortabilityFormat.FileExtension;

        return "noctua-pacote-" + _clock.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + PortabilityFormat.FileExtension;
    }

    private static string Slug(string name)
    {
        var builder = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            builder.Append(char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
        }

        var slug = string.Join('-', builder.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length == 0 ? "automacao" : slug;
    }

    /// <summary>Consultas por id com cache, só dentro da exportação.</summary>
    private sealed class Lookups
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly CancellationToken _cancellationToken;
        private readonly Dictionary<Guid, string?> _profiles = new();
        private readonly Dictionary<Guid, Dictionary<Guid, string>> _columns = new();

        public Lookups(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
        {
            _unitOfWork = unitOfWork;
            _cancellationToken = cancellationToken;
        }

        public Task<ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace?> WorkspaceAsync(Guid id)
            => _unitOfWork.WorkspaceRepository.GetByIdAsync(id, _cancellationToken);

        public Task<AutomationAggregate?> AutomationAsync(Guid id)
            => _unitOfWork.AutomationRepository.GetByIdAsync(id, _cancellationToken);

        public async Task<string?> FolderPathAsync(Guid? folderId)
            => folderId is { } id ? (await _unitOfWork.FolderRepository.GetByIdAsync(id, _cancellationToken))?.Path : null;

        public async Task<PortableAutomationEmail?> AutomationEmailAsync(Guid automationId)
        {
            var rule = await _unitOfWork.AutomationEmailRepository.GetByAutomationAsync(automationId, _cancellationToken);
            if (rule is null)
                return null;

            var account = (await _unitOfWork.EmailAccountRepository.GetByIdAsync(rule.AccountId, _cancellationToken))?.Name;
            var template = rule.TemplateId is { } templateId ? (await _unitOfWork.EmailTemplateRepository.GetReadOnlyAsync(templateId, _cancellationToken))?.Name : null;
            return new PortableAutomationEmail(account, rule.Recipients, rule.Enabled, rule.SendOn, rule.Subject, template, rule.Message);
        }

        public async Task<PortableStepEmail?> StepEmailAsync(ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects.StepEmail? email)
        {
            if (email is null)
                return null;

            var account = email.AccountId == Guid.Empty ? null : (await _unitOfWork.EmailAccountRepository.GetByIdAsync(email.AccountId, _cancellationToken))?.Name;
            var template = email.TemplateId is { } templateId ? (await _unitOfWork.EmailTemplateRepository.GetReadOnlyAsync(templateId, _cancellationToken))?.Name : null;
            return new PortableStepEmail(account, email.Recipients, template, email.Subject, template is null ? email.Format : null);
        }

        public async Task<string?> ProfileNameAsync(Guid? id)
        {
            if (id is not { } profileId)
                return null;
            if (!_profiles.TryGetValue(profileId, out var name))
                _profiles[profileId] = name = (await _unitOfWork.ModelProfileRepository.GetByIdAsync(profileId, _cancellationToken))?.Name;
            return name;
        }

        public async Task<PortableDestination?> DestinationAsync(ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects.DestinationRef? reference)
        {
            if (reference is null)
                return null;

            if (reference.Kind == DestinationKind.Board)
            {
                var names = await ColumnNamesAsync(reference.Id);
                var board = names.Count == 0 ? null : await _unitOfWork.BoardRepository.GetByIdAsync(reference.Id, _cancellationToken);
                return board is null ? null : new PortableDestination(DestinationKind.Board, board.Name);
            }

            var list = await _unitOfWork.TodoListRepository.GetByIdAsync(reference.Id, _cancellationToken);
            return list is null ? null : new PortableDestination(DestinationKind.TodoList, list.Name);
        }

        public async Task<Dictionary<Guid, string>> ColumnNamesAsync(Guid boardId)
        {
            if (!_columns.TryGetValue(boardId, out var names))
            {
                var board = await _unitOfWork.BoardRepository.GetByIdAsync(boardId, _cancellationToken);
                _columns[boardId] = names = board?.Columns.ToDictionary(c => c.Id, c => c.Name) ?? new Dictionary<Guid, string>();
            }

            return names;
        }
    }
}
