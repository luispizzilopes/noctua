using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.Organization.Requests;
using ExtendFile.Noctua.Application.Modules.Organization.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Organization;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Organization.Constants;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Organization.Commands;

/// <summary>Renomeia e/ou define a cor (RN-A20).</summary>
public record UpdateTagCommand(Guid Id, UpdateTagRequest Request) : IRequest<ErrorOr<TagResponse>>;

/// <summary>Passa as automações de <c>SourceId</c> para <c>TargetId</c> sem duplicar e remove a de origem (RN-A20).</summary>
public record MergeTagCommand(Guid SourceId, MergeTagRequest Request) : IRequest<ErrorOr<TagResponse>>;

public class UpdateTagCommandValidator : AbstractValidator<UpdateTagCommand>
{
    public UpdateTagCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe os dados da etiqueta.");
}

public class MergeTagCommandValidator : AbstractValidator<MergeTagCommand>
{
    public MergeTagCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe a etiqueta de destino.");
}

public class TagCommandHandlers :
    IRequestHandler<UpdateTagCommand, ErrorOr<TagResponse>>,
    IRequestHandler<MergeTagCommand, ErrorOr<TagResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly AutomationVersioning _versioning;

    public TagCommandHandlers(IUnitOfWork unitOfWork, IClock clock, AutomationVersioning versioning)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _versioning = versioning;
    }

    public async Task<ErrorOr<TagResponse>> Handle(UpdateTagCommand command, CancellationToken cancellationToken)
    {
        var tag = await _unitOfWork.TagRepository.GetByIdAsync(command.Id, cancellationToken);
        if (tag is null)
            return OrganizationErrors.TagNotFound;

        var request = command.Request;
        if (request.Name is not null)
        {
            var name = TagName.Create(request.Name);
            if (name.IsError)
                return name.Errors;

            var other = await _unitOfWork.TagRepository.GetByNormalizedNameAsync(name.Value.Normalized, cancellationToken);
            if (other is not null && other.Id != tag.Id)
                return OrganizationErrors.TagNameInUse;

            tag.Rename(name.Value);
        }

        if (request.Color is not null)
        {
            var colored = tag.SetColor(request.Color);
            if (colored.IsError)
                return colored.Errors;
        }

        await _unitOfWork.CommitAsync(cancellationToken);
        return await UsageOfAsync(tag.Id, cancellationToken);
    }

    public async Task<ErrorOr<TagResponse>> Handle(MergeTagCommand command, CancellationToken cancellationToken)
    {
        if (command.SourceId == command.Request.TargetId)
            return OrganizationErrors.TagMergeSame;

        var source = await _unitOfWork.TagRepository.GetByIdAsync(command.SourceId, cancellationToken);
        var target = await _unitOfWork.TagRepository.GetByIdAsync(command.Request.TargetId, cancellationToken);
        if (source is null || target is null)
            return OrganizationErrors.TagNotFound;

        var now = _clock.UtcNow;
        foreach (var automation in await _unitOfWork.AutomationRepository.ListByTagAsync(source.Id, cancellationToken))
        {
            var before = _versioning.Snapshot(automation);
            if (automation.ReplaceTag(source.Id, target, now))
                await _versioning.RecordIfChangedAsync(automation, before, cancellationToken);
        }

        // Uma só gravação: as ligações são movidas e a etiqueta de origem sai juntas.
        _unitOfWork.TagRepository.Remove(source);
        await _unitOfWork.CommitAsync(cancellationToken);
        return await UsageOfAsync(target.Id, cancellationToken);
    }

    private async Task<ErrorOr<TagResponse>> UsageOfAsync(Guid id, CancellationToken cancellationToken)
    {
        var usage = (await _unitOfWork.TagRepository.ListWithUsageAsync(cancellationToken)).FirstOrDefault(u => u.Tag.Id == id);
        return usage is null ? OrganizationErrors.TagNotFound : TagResponse.From(usage);
    }
}
