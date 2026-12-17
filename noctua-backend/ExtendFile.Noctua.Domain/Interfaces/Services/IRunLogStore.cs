namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Uma linha do log: <c>{ts, stepRunId, attempt, type, payload}</c>. O payload já vem mascarado (RN-P10).</summary>
public sealed record RunLogEntry(DateTime TimestampUtc, Guid StepRunId, int Attempt, string Type, string PayloadJson);

public sealed record RunLogPage(IReadOnlyList<RunLogEntry> Entries, int Total);

/// <summary>Log completo de uma execução, em <c>~/.noctua/logs/&lt;runId&gt;.jsonl</c>, só de acréscimo (RN-E01).</summary>
public interface IRunLogStore
{
    Task AppendAsync(Guid runId, IReadOnlyList<RunLogEntry> entries, CancellationToken cancellationToken = default);

    /// <summary>Apaga o log completo da execução (retenção, RN-E11). Sem log, não faz nada.</summary>
    Task DeleteAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>Linhas em ordem, a partir de <paramref name="skip"/>.</summary>
    Task<RunLogPage> ReadAsync(Guid runId, int skip, int take, CancellationToken cancellationToken = default);
}
