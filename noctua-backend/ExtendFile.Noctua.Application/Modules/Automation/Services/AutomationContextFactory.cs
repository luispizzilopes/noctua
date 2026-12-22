using ExtendFile.Noctua.Application.Modules.Organization.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.Services;

/// <summary>
/// Monta o que o agregado precisa saber do resto do sistema, só do que a definição referencia: espaços de trabalho,
/// destinos, perfis de modelo, segredos, o Claude Code e o grafo de gatilhos encadeados. O agregado decide.
/// </summary>
public class AutomationContextFactory
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IPathResolver _pathResolver;
    private readonly IClaudeCodeRunner _claudeRunner;
    private readonly IModelTestHistory _modelTestHistory;
    private readonly IPlatformInfo _platform;
    private readonly TagResolver _tagResolver;

    public AutomationContextFactory(
        IUnitOfWork unitOfWork, IClock clock, IPathResolver pathResolver, IClaudeCodeRunner claudeRunner, IModelTestHistory modelTestHistory,
        IPlatformInfo platform, TagResolver tagResolver)
    {
        _tagResolver = tagResolver;
        _platform = platform;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _pathResolver = pathResolver;
        _claudeRunner = claudeRunner;
        _modelTestHistory = modelTestHistory;
    }

    public async Task<AuthoringRules> BuildRulesAsync(AutomationDocument document, CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);

        var workspaces = new Dictionary<Guid, WorkspaceInfo>();
        foreach (var id in (document.Steps ?? []).Where(s => s.WorkspaceId is not null).Select(s => s.WorkspaceId!.Value).Distinct())
        {
            var workspace = await _unitOfWork.WorkspaceRepository.GetByIdAsync(id, cancellationToken);
            if (workspace is not null)
                workspaces[id] = new WorkspaceInfo(workspace.Name, workspace.Path, workspace.Kind, _pathResolver.IsAccessible(workspace.Path));
        }

        var destinations = new Dictionary<Guid, DestinationInfo>();
        var references = (document.Steps ?? []).Select(s => s.DestinationOverride).Append(document.Destination)
            .Where(d => d is not null).Select(d => d!).Distinct();
        foreach (var reference in references)
        {
            var info = await FindDestinationAsync(reference.Kind, reference.Id, cancellationToken);
            if (info is not null)
                destinations[reference.Id] = info;
        }

        var chain = await _unitOfWork.AutomationRepository.GetChainGraphAsync(cancellationToken);
        var tags = await _tagResolver.ResolveAsync(document.Tags, cancellationToken);
        return new AuthoringRules(_clock.UtcNow, settings.Limits.MinIntervalMinutes, workspaces, destinations, chain, tags);
    }

    public async Task<ActivationContext> BuildActivationAsync(AutomationAggregate automation, CancellationToken cancellationToken = default)
    {
        var document = automation.ToDocument();
        var rules = await BuildRulesAsync(document, cancellationToken);

        var status = await _claudeRunner.GetStatusAsync(cancellationToken);
        var ready = !status.IsError && status.Value.Ready;
        var message = status.IsError ? status.FirstError.Description : status.Value.Message;

        var secretNames = (document.Steps ?? []).SelectMany(s => SecretReferences.Extract(s.Instruction).Concat((s.Http?.Texts() ?? []).SelectMany(SecretReferences.Extract)).Concat((s.Polling?.Texts() ?? []).SelectMany(SecretReferences.Extract)).Concat((s.Callback?.Texts() ?? []).SelectMany(SecretReferences.Extract))).Distinct().ToList();
        var existingSecrets = secretNames.Count == 0
            ? new HashSet<string>()
            : (await _unitOfWork.SecretRepository.GetByNamesAsync(secretNames, cancellationToken)).Select(s => s.Name).ToHashSet();

        var profiles = new Dictionary<Guid, ModelProfileInfo>();
        var profileIds = (document.Steps ?? []).Select(s => s.ModelProfileId).Append(document.ModelProfileId)
            .Where(id => id is not null).Select(id => id!.Value).Distinct();
        foreach (var id in profileIds)
        {
            var profile = await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken);
            if (profile is not null)
                profiles[id] = new ModelProfileInfo(profile.Name, profile.Model);
        }

        var failed = await _modelTestHistory.GetFailedModelsAsync(cancellationToken);

        var emailAccounts = new HashSet<Guid>();
        var emailTemplates = new HashSet<Guid>();
        foreach (var email in (document.Steps ?? []).Where(s => s.ActionType == ActionType.Email).Select(s => s.Email).Where(e => e is not null))
        {
            if (email!.AccountId != Guid.Empty && await _unitOfWork.EmailAccountRepository.GetByIdAsync(email.AccountId, cancellationToken) is not null)
                emailAccounts.Add(email.AccountId);
            if (email.TemplateId is { } templateId && await _unitOfWork.EmailTemplateRepository.GetReadOnlyAsync(templateId, cancellationToken) is not null)
                emailTemplates.Add(templateId);
        }

        var platform = await _platform.CheckAsync(cancellationToken);

        return new ActivationContext(
            rules, ready, message, existingSecrets, profiles, failed, emailAccounts, emailTemplates, platform.ShellAvailable, platform.ShellMessage);
    }

    private async Task<DestinationInfo?> FindDestinationAsync(DestinationKind kind, Guid id, CancellationToken cancellationToken)
    {
        if (kind == DestinationKind.Board)
        {
            var board = await _unitOfWork.BoardRepository.GetByIdAsync(id, cancellationToken);
            return board is null ? null : new DestinationInfo(kind, board.Name, board.Columns.Select(c => c.Id).ToHashSet());
        }

        var list = await _unitOfWork.TodoListRepository.GetByIdAsync(id, cancellationToken);
        return list is null ? null : new DestinationInfo(kind, list.Name, new HashSet<Guid>());
    }
}
