using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Shared.Constants;

public static class TaskContentErrors
{
    public static readonly Error TitleInvalid = Error.Validation(
        "Task.Title",
        $"O título é obrigatório e deve ter no máximo {TaskContent.TitleMaxLength} caracteres.");

    public static readonly Error SummaryInvalid = Error.Validation(
        "Task.Summary", $"O resumo deve ter no máximo {TaskContent.SummaryMaxLength} caracteres.");

    public static readonly Error LabelsInvalid = Error.Validation(
        "Task.Labels",
        $"Use no máximo {TaskContent.MaxLabels} etiquetas, cada uma com até {TaskContent.LabelMaxLength} caracteres.");

    public static readonly Error ArtifactsInvalid = Error.Validation(
        "Task.Artifacts",
        $"Use no máximo {TaskContent.MaxArtifacts} artefatos, cada um com tipo válido, rótulo de até {TaskContent.ArtifactLabelMaxLength} e destino de até {TaskContent.ArtifactTargetMaxLength} caracteres.");

    public static readonly Error RunStateInvalid = Error.Validation(
        "Task.RunState", "O estado da execução é inválido.");
}
