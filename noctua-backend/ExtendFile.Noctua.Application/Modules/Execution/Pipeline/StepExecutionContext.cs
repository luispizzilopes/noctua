using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

/// <summary>
/// O que os passos do pipeline compartilham numa execução de etapa: cada um lê o que os anteriores deixaram e acrescenta
/// o seu. Dura uma etapa; não é reaproveitado.
/// </summary>
public sealed class StepExecutionContext
{
    private readonly List<Func<Task>> _cleanups = [];
    private readonly HashSet<string> _touchedFiles = new(StringComparer.Ordinal);

    public StepExecutionContext(StepExecutionRequest request, ISecretMasker masker, RunLogSession log, DateTime localNow)
    {
        Request = request;
        Masker = masker;
        Log = log;
        LocalNow = localNow;
    }

    public StepExecutionRequest Request { get; }
    public ISecretMasker Masker { get; }
    public RunLogSession Log { get; }

    /// <summary>Hora da execução no fuso da automação.</summary>
    public DateTime LocalNow { get; }

    // ---- derivados da etapa

    public PermissionSet Permissions => Request.Step.Permissions ?? ActionTypeCatalog.Get(Request.Step.ActionType).Permissions;

    /// <summary>Campos pedidos ao Claude: os da etapa (a definição guardada já traz os do tipo de ação, que o usuário pode ter editado).</summary>
    public IReadOnlyList<ReturnField> ReturnFields => Request.Step.ReturnFields ?? ActionTypeCatalog.Get(Request.Step.ActionType).ReturnFields;

    /// <summary>Os campos da etapa são obrigatórios (RN-S13); sem nenhum campo, o texto do resultado basta.</summary>
    public bool RequireFields => ReturnFields.Count > 0;

    public TimeSpan Timeout => TimeSpan.FromMinutes(
        Request.Step.MaxDurationMinutes ?? ActionTypeCatalog.Get(Request.Step.ActionType).MaxDurationMinutes);

    // ---- preenchidos pelos passos

    public ResolvedModel? Model { get; set; }

    /// <summary>Modelo em uso agora: o principal ou, depois da troca, o reserva.</summary>
    public string? CurrentModel { get; set; }
    public string? SwitchedFromModel { get; set; }

    /// <summary>Modelo que o Claude Code disse ter usado; só para exibir. Nunca alimenta uma nova chamada (retentativa ou correção).</summary>
    public string? ReportedModel { get; set; }

    public string WorkingDirectory { get; set; } = string.Empty;
    public string? RepositoryPath { get; set; }
    public string? BaseBranch { get; set; }
    public string? Branch { get; set; }
    public string? WorktreePath { get; set; }
    public bool UsesTemporaryFolder { get; set; }

    public string Instruction { get; set; } = string.Empty;
    public ToolSet Tools { get; set; } = new([], [], [], Domain.Modules.Claude.Enums.ClaudePermissionMode.Default);

    public string? ResultText { get; set; }
    public string? SessionId { get; set; }
    public bool CostEnabled { get; set; }

    public ParsedResult? Result { get; set; }
    public StepArtifacts Artifacts { get; set; } = StepArtifacts.Empty;
    public string? Warning { get; set; }

    public List<BlockedAction> BlockedActions { get; } = [];
    public StepUsage? Usage { get; private set; }

    /// <summary>Arquivos que o Claude criou ou alterou (caminhos relativos à pasta de trabalho).</summary>
    public IReadOnlyCollection<string> TouchedFiles => _touchedFiles;

    public void Touch(string relativePath) => _touchedFiles.Add(relativePath);

    public void AddUsage(long durationMs, long input, long output, long cacheRead, long cacheCreation, decimal? cost)
    {
        var current = Usage ?? new StepUsage(0, 0, 0, 0, 0, null);
        Usage = new StepUsage(
            current.DurationMs + durationMs, current.InputTokens + input, current.OutputTokens + output,
            current.CacheReadTokens + cacheRead, current.CacheCreationTokens + cacheCreation,
            cost is null && current.CostUsd is null ? null : (current.CostUsd ?? 0) + (cost ?? 0));
    }

    /// <summary>Registra o que deve rodar no fim, dê certo ou não (ex.: remover a worktree).</summary>
    public void OnCleanup(Func<Task> cleanup) => _cleanups.Add(cleanup);

    public async Task RunCleanupsAsync()
    {
        foreach (var cleanup in Enumerable.Reverse(_cleanups))
            await cleanup();

        _cleanups.Clear();
    }

    public StepRunDetails BuildDetails() => new(
        EffectiveModel: ReportedModel ?? CurrentModel,
        SwitchedFromModel: SwitchedFromModel,
        Unrestricted: Request.Step.Unrestricted,
        Usage: Usage,
        BlockedActions: BlockedActions.ToList(),
        Artifacts: Artifacts,
        SessionId: SessionId,
        Warning: Warning);

    /// <summary>O que já foi alterado, para o resultado de uma etapa interrompida (RN-E04).</summary>
    public IReadOnlyList<string> PartialChanges()
    {
        var changes = TouchedFiles.ToList();
        if (Branch is not null)
            changes.Add($"branch {Branch}");
        return changes;
    }
}
