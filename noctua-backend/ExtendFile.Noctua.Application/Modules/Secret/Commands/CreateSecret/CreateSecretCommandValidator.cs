using ExtendFile.Noctua.Domain.Modules.Secret.Constants;
using FluentValidation;
using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Application.Modules.Secret.Commands.CreateSecret;

public class CreateSecretCommandValidator : AbstractValidator<CreateSecretCommand>
{
    public const int ValueMaxLength = 10_000;

    public CreateSecretCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("O nome do segredo é obrigatório.")
            .Must(SecretAggregate.IsValidName).WithMessage(SecretErrors.NameInvalid.Description);

        RuleFor(x => x.Request.Value)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage(SecretErrors.ValueEmpty.Description)
            .MaximumLength(ValueMaxLength).WithMessage($"O valor deve ter no máximo {ValueMaxLength} caracteres.");

        RuleFor(x => x.Request.Description)
            .MaximumLength(SecretAggregate.DescriptionMaxLength).WithMessage(SecretErrors.DescriptionInvalid.Description);
    }
}
