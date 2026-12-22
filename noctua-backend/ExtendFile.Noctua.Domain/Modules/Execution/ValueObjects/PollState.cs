using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

/// <summary>
/// O estado de espera de uma etapa de polling, guardado na passagem pela etapa (decisão 2 do ADR-13): cada consulta é outra
/// passagem pela fila, e este estado é o que sobrevive entre elas e a reinício (RN-H23).
/// </summary>
/// <param name="InitialResponse">Resposta da requisição inicial, mascarada e limitada a 64 KB (JSON com status, cabecalhos e corpo).</param>
/// <param name="InFlight">Há uma consulta em andamento; nunca há duas (RN-H23).</param>
/// <param name="AttemptsPruned">Consultas já apagadas do histórico por excederem as 50 últimas (RN-H24).</param>
/// <param name="ManualPending">A próxima consulta foi pedida pelo usuário ("Consultar agora", RN-H25).</param>
public sealed record PollState(
    PollPhase Phase,
    int Attempts = 0,
    int ConsecutiveFailures = 0,
    DateTime? DeadlineAtUtc = null,
    DateTime? NextPollAtUtc = null,
    DateTime? LastPollEndedAtUtc = null,
    string? InitialResponse = null,
    bool InitialResponseTruncated = false,
    bool InFlight = false,
    int AttemptsPruned = 0,
    bool ManualPending = false,
    string? ManualBy = null)
{
    public static PollState Start { get; } = new(PollPhase.Initial);
}

/// <summary>Uma consulta feita, antes de ganhar o número e a marca de manual (RN-H24). Sem corpo bruto; o resumo vem mascarado.</summary>
public sealed record PollAttemptRecord(DateTime StartedAtUtc, long DurationMs, int? HttpStatus, PollAttemptResult Result, string? Summary);

/// <summary>O que uma passagem da etapa de polling deixa para o motor gravar: o novo estado e a consulta feita, se houve.</summary>
public sealed record PollReport(PollState State, PollAttemptRecord? Attempt = null);
