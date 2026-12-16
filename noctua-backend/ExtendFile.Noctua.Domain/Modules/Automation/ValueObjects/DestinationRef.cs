using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>Destino dos resultados: um quadro ou uma TODO list (RN-K03).</summary>
public sealed record DestinationRef(DestinationKind Kind, Guid Id);
