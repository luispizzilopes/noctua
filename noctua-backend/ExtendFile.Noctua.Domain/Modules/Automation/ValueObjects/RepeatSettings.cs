namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// Repetição por item (RN-S17 a RN-S19): a etapa roda uma vez para cada item do campo de lista
/// <paramref name="Field"/> da etapa anterior <paramref name="SourceStepKey"/>.
/// </summary>
/// <param name="MaxItems">Nulo: o padrão da instância (RN-S18).</param>
/// <param name="EndStepKey">Última etapa do bloco repetido; nulo = só esta etapa.</param>
public sealed record RepeatSettings(string SourceStepKey, string Field, int? MaxItems = null, string? EndStepKey = null);
