using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>Campo de retorno definido pelo usuário (RN-S12, RN-S13). <c>Min</c>/<c>Max</c> só valem para números.</summary>
public sealed record ReturnField(string Name, ReturnFieldType Type, double? Min = null, double? Max = null, string? Description = null);
