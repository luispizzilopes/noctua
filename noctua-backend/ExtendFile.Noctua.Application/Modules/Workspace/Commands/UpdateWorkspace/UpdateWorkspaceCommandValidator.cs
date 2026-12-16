using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;
using FluentValidation;
using WorkspaceAggregate = ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Commands.UpdateWorkspace;

public class UpdateWorkspaceCommandValidator : AbstractValidator<UpdateWorkspaceCommand>
{
    public UpdateWorkspaceCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("O id do espaço de trabalho é obrigatório.");

        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("O nome é obrigatório.")
            .MaximumLength(WorkspaceAggregate.NameMaxLength).WithMessage($"O nome deve ter no máximo {WorkspaceAggregate.NameMaxLength} caracteres.");

        RuleFor(x => x.Request.Path)
            .NotEmpty().WithMessage("O caminho da pasta é obrigatório.")
            .MaximumLength(WorkspaceAggregate.PathMaxLength).WithMessage($"O caminho deve ter no máximo {WorkspaceAggregate.PathMaxLength} caracteres.");

        RuleFor(x => x.Request.Description)
            .MaximumLength(WorkspaceAggregate.DescriptionMaxLength).WithMessage(WorkspaceErrors.DescriptionInvalid.Description);

        RuleFor(x => x.Request.BaseBranch)
            .MaximumLength(WorkspaceAggregate.BranchMaxLength).WithMessage($"A branch base deve ter no máximo {WorkspaceAggregate.BranchMaxLength} caracteres.");

        RuleFor(x => x.Request.LocalChangesPolicy)
            .IsInEnum().When(x => x.Request.LocalChangesPolicy.HasValue).WithMessage(WorkspaceErrors.PolicyInvalid.Description);
    }
}
