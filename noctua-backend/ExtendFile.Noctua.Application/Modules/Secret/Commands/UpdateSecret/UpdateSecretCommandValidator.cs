using ExtendFile.Noctua.Application.Modules.Secret.Commands.CreateSecret;
using ExtendFile.Noctua.Domain.Modules.Secret.Constants;
using FluentValidation;
using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Application.Modules.Secret.Commands.UpdateSecret;

public class UpdateSecretCommandValidator : AbstractValidator<UpdateSecretCommand>
{
    public UpdateSecretCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("O nome do segredo é obrigatório.");

        // Valor ausente (null) mantém o atual; se vier, não pode ser vazio.
        RuleFor(x => x.Request.Value)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().When(x => x.Request.Value is not null).WithMessage(SecretErrors.ValueEmpty.Description)
            .MaximumLength(CreateSecretCommandValidator.ValueMaxLength)
            .WithMessage($"O valor deve ter no máximo {CreateSecretCommandValidator.ValueMaxLength} caracteres.");

        RuleFor(x => x.Request.Description)
            .MaximumLength(SecretAggregate.DescriptionMaxLength).WithMessage(SecretErrors.DescriptionInvalid.Description);
    }
}
