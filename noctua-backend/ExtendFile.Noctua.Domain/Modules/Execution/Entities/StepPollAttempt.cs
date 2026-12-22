using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Entities;

/// <summary>Uma consulta de uma etapa de polling (RN-H24): horário, status, duração, resultado e resumo mascarado, nunca o corpo.</summary>
public class StepPollAttempt
{
    public const int SummaryMaxLength = 500;
    public const int KeepLast = 50;

    public Guid Id { get; private set; }
    public Guid StepRunId { get; private set; }
    public int Number { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public long DurationMs { get; private set; }
    public int? HttpStatus { get; private set; }
    public PollAttemptResult Result { get; private set; }
    public bool Manual { get; private set; }
    public string? ManualBy { get; private set; }
    public string? Summary { get; private set; }

    private StepPollAttempt() { }

    internal StepPollAttempt(Guid stepRunId, int number, ValueObjects.PollAttemptRecord record, bool manual, string? manualBy)
    {
        Id = Guid.NewGuid();
        StepRunId = stepRunId;
        Number = number;
        StartedAtUtc = record.StartedAtUtc;
        DurationMs = record.DurationMs;
        HttpStatus = record.HttpStatus;
        Result = record.Result;
        Manual = manual;
        ManualBy = manualBy;
        Summary = record.Summary is { Length: > SummaryMaxLength } text ? text[..(SummaryMaxLength - 1)] + "…" : record.Summary;
    }
}
