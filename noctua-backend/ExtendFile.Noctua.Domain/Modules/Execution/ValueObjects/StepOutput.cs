namespace ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

/// <summary>Retorno de uma etapa: o resumo e os campos definidos para a etapa, em JSON. O log completo vive em arquivo.</summary>
public sealed record StepOutput(string Summary, string FieldsJson = "{}");
