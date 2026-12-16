using ExtendFile.Noctua.Domain.Modules.Shared.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

/// <summary>Link, arquivo ou PR produzido pela tarefa. <paramref name="Target"/> é a URL ou o caminho.</summary>
public sealed record TaskArtifact(TaskArtifactKind Kind, string Label, string Target);
