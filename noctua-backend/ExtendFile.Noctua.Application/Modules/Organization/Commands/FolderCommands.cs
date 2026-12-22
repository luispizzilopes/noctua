using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Organization.Requests;
using ExtendFile.Noctua.Application.Modules.Organization.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.Constants;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Organization.Commands;

public record CreateFolderCommand(CreateFolderRequest Request) : IRequest<ErrorOr<FolderResponse>>;

public record RenameFolderCommand(Guid Id, RenameFolderRequest Request) : IRequest<ErrorOr<FolderResponse>>;

public record MoveFolderCommand(Guid Id, MoveFolderRequest Request) : IRequest<ErrorOr<FolderResponse>>;

/// <summary>Exclui a pasta; automações e subpastas sobem para a pasta pai e nunca são excluídas (RN-A18).</summary>
public record DeleteFolderCommand(Guid Id) : IRequest<ErrorOr<DeleteFolderResponse>>;

public class CreateFolderCommandValidator : AbstractValidator<CreateFolderCommand>
{
    public CreateFolderCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe os dados da pasta.");
}

public class RenameFolderCommandValidator : AbstractValidator<RenameFolderCommand>
{
    public RenameFolderCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe o novo nome da pasta.");
}

public class MoveFolderCommandValidator : AbstractValidator<MoveFolderCommand>
{
    public MoveFolderCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe a pasta de destino.");
}

public class FolderCommandHandlers :
    IRequestHandler<CreateFolderCommand, ErrorOr<FolderResponse>>,
    IRequestHandler<RenameFolderCommand, ErrorOr<FolderResponse>>,
    IRequestHandler<MoveFolderCommand, ErrorOr<FolderResponse>>,
    IRequestHandler<DeleteFolderCommand, ErrorOr<DeleteFolderResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public FolderCommandHandlers(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<FolderResponse>> Handle(CreateFolderCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        Folder? parent = null;
        if (request.ParentId is { } parentId)
        {
            parent = await _unitOfWork.FolderRepository.GetByIdAsync(parentId, cancellationToken);
            if (parent is null)
                return OrganizationErrors.ParentFolderNotFound;
        }

        var siblings = await _unitOfWork.FolderRepository.ListSiblingNamesAsync(request.ParentId, null, cancellationToken);
        var folder = Folder.Create(request.Name, parent, siblings, _clock.UtcNow);
        if (folder.IsError)
            return folder.Errors;

        await _unitOfWork.FolderRepository.AddAsync(folder.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return FolderResponse.From(folder.Value);
    }

    public async Task<ErrorOr<FolderResponse>> Handle(RenameFolderCommand command, CancellationToken cancellationToken)
    {
        var folder = await _unitOfWork.FolderRepository.GetByIdAsync(command.Id, cancellationToken);
        if (folder is null)
            return OrganizationErrors.FolderNotFound;

        var siblings = await _unitOfWork.FolderRepository.ListSiblingNamesAsync(folder.ParentId, folder.Id, cancellationToken);
        var descendants = await _unitOfWork.FolderRepository.ListDescendantsAsync(folder, cancellationToken);
        var renamed = folder.Rename(command.Request.Name, siblings, descendants, _clock.UtcNow);
        if (renamed.IsError)
            return renamed.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return FolderResponse.From(folder);
    }

    public async Task<ErrorOr<FolderResponse>> Handle(MoveFolderCommand command, CancellationToken cancellationToken)
    {
        var folder = await _unitOfWork.FolderRepository.GetByIdAsync(command.Id, cancellationToken);
        if (folder is null)
            return OrganizationErrors.FolderNotFound;

        Folder? parent = null;
        if (command.Request.ParentId is { } parentId)
        {
            parent = await _unitOfWork.FolderRepository.GetByIdAsync(parentId, cancellationToken);
            if (parent is null)
                return OrganizationErrors.ParentFolderNotFound;
        }

        var siblings = await _unitOfWork.FolderRepository.ListSiblingNamesAsync(command.Request.ParentId, folder.Id, cancellationToken);
        var descendants = await _unitOfWork.FolderRepository.ListDescendantsAsync(folder, cancellationToken);
        var moved = folder.Move(parent, siblings, descendants, _clock.UtcNow);
        if (moved.IsError)
            return moved.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return FolderResponse.From(folder);
    }

    public async Task<ErrorOr<DeleteFolderResponse>> Handle(DeleteFolderCommand command, CancellationToken cancellationToken)
    {
        var folder = await _unitOfWork.FolderRepository.GetByIdAsync(command.Id, cancellationToken);
        if (folder is null)
            return OrganizationErrors.FolderNotFound;

        var now = _clock.UtcNow;
        var descendants = await _unitOfWork.FolderRepository.ListDescendantsAsync(folder, cancellationToken);
        var children = descendants.Where(d => d.ParentId == folder.Id).ToList();
        var parentSiblings = await _unitOfWork.FolderRepository.ListSiblingNamesAsync(folder.ParentId, null, cancellationToken);

        var lifted = folder.LiftChildren(children, descendants, parentSiblings, now);
        if (lifted.IsError)
            return lifted.Errors;

        // Só as automações desta pasta sobem; as das subpastas continuam nelas.
        var automations = await _unitOfWork.AutomationRepository.ListByFolderAsync(folder.Id, includeSubfolders: false, cancellationToken);
        foreach (var automation in automations)
            automation.MoveToFolder(folder.ParentId, now);

        _unitOfWork.FolderRepository.Remove(folder);
        await _unitOfWork.CommitAsync(cancellationToken);
        return new DeleteFolderResponse(folder.ParentId, automations.Count, children.Count);
    }
}
