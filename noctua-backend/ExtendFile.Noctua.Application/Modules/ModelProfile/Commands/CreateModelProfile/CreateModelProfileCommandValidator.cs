using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;
using FluentValidation;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.CreateModelProfile;

public class CreateModelProfileCommandValidator : AbstractValidator<CreateModelProfileCommand>
{
    public CreateModelProfileCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("O nome é obrigatório.")
            .MaximumLength(ModelProfileAggregate.NameMaxLength).WithMessage($"O nome deve ter no máximo {ModelProfileAggregate.NameMaxLength} caracteres.");

        RuleFor(x => x.Request.Provider)
            .MaximumLength(ModelProviders.MaxLength).WithMessage(ModelProfileErrors.ProviderNotSupported.Description);

        RuleFor(x => x.Request.Model)
            .NotEmpty().WithMessage("O modelo é obrigatório.")
            .MaximumLength(ClaudeModelName.MaxLength).WithMessage(ModelProfileErrors.ModelInvalid.Description);

        RuleFor(x => x.Request.FallbackModel)
            .MaximumLength(ClaudeModelName.MaxLength).WithMessage(ModelProfileErrors.FallbackModelInvalid.Description);

        RuleFor(x => x.Request.MaxTurns)
            .InclusiveBetween(ModelProfileAggregate.MaxTurnsMin, ModelProfileAggregate.MaxTurnsMax)
            .When(x => x.Request.MaxTurns.HasValue).WithMessage(ModelProfileErrors.MaxTurnsInvalid.Description);
    }
}
