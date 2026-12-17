namespace ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

/// <summary>"Encontrada de novo": a data e a execução que reencontraram uma tarefa ainda aberta (RN-K10).</summary>
public sealed record TaskRecurrence(DateTime AtUtc, Guid? RunId);
