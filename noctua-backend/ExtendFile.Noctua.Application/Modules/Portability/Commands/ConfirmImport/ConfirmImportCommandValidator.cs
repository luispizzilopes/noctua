using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Portability.Commands.ConfirmImport;

public class ConfirmImportCommandValidator : AbstractValidator<ConfirmImportCommand>
{
    public ConfirmImportCommandValidator()
    {
        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Envie o arquivo a importar.");

        RuleFor(x => x.AnalysisHash)
            .NotEmpty().WithMessage("Informe o hash devolvido pela análise do mesmo arquivo.");
    }
}
