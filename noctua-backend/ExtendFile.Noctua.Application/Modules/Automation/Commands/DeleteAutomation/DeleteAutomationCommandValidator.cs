using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.DeleteAutomation;

public class DeleteAutomationCommandValidator : AbstractValidator<DeleteAutomationCommand>
{
    public DeleteAutomationCommandValidator()
    {
        RuleFor(x => x.Request.Confirm)
            .Equal(true).WithMessage(AutomationErrors.DeleteNotConfirmed.Description);

        RuleFor(x => x.Request.KeepHistory)
            .NotNull().WithMessage(AutomationErrors.DeleteHistoryChoiceMissing.Description);
    }
}
