using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.Organization.Requests;
using ExtendFile.Noctua.Application.Modules.Organization.Responses;
using ExtendFile.Noctua.Application.Modules.Organization.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Organization.Constants;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using FluentValidation;
using MediatR;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Organization.Commands;

/// <summary>
/// Ativar, pausar, mover ou etiquetar várias automações de uma vez, por seleção, pasta ou etiqueta (RN-A21). Cada
/// automação tem o próprio resultado; a falha de uma não impede as demais. Nunca exclui e nunca interrompe execuções em andamento.
/// </summary>
public record BulkAutomationCommand(BulkAutomationRequest Request) : IRequest<ErrorOr<BulkAutomationResponse>>;

public class BulkAutomationCommandValidator : AbstractValidator<BulkAutomationCommand>
{
    public const int MaxSelection = 500;

    public BulkAutomationCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Informe a seleção e a ação.");
        RuleFor(x => x.Request.Selector).NotNull().WithMessage("Informe a seleção.").When(x => x.Request is not null);
        RuleFor(x => x.Request.Action).NotNull().WithMessage("Informe a ação.").When(x => x.Request is not null);

        When(x => x.Request?.Selector is not null, () =>
        {
            RuleFor(x => x.Request.Selector.Kind).IsInEnum().WithMessage("A seleção é inválida.");
            RuleFor(x => x.Request.Selector.Ids)
                .NotEmpty().WithMessage("Escolha ao menos uma automação.")
                .Must(ids => ids!.Count <= MaxSelection).WithMessage($"Escolha no máximo {MaxSelection} automações por vez.")
                .When(x => x.Request.Selector.Kind == BulkSelectorKind.Ids);
            RuleFor(x => x.Request.Selector.FolderId).NotNull().WithMessage("Informe a pasta.")
                .When(x => x.Request.Selector.Kind == BulkSelectorKind.Folder);
            RuleFor(x => x.Request.Selector.TagId).NotNull().WithMessage("Informe a etiqueta.")
                .When(x => x.Request.Selector.Kind == BulkSelectorKind.Tag);
        });

        When(x => x.Request?.Action is not null, () =>
        {
            RuleFor(x => x.Request.Action.Kind).IsInEnum().WithMessage("A ação é inválida.");
            RuleFor(x => x.Request.Action.Tag).NotEmpty().WithMessage("Informe a etiqueta.")
                .When(x => x.Request.Action.Kind is BulkActionKind.AddTag or BulkActionKind.RemoveTag);
        });
    }
}

public class BulkAutomationCommandHandler : IRequestHandler<BulkAutomationCommand, ErrorOr<BulkAutomationResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly AutomationContextFactory _contextFactory;
    private readonly AutomationVersioning _versioning;
    private readonly TagResolver _tagResolver;

    public BulkAutomationCommandHandler(
        IUnitOfWork unitOfWork, IClock clock, AutomationContextFactory contextFactory, AutomationVersioning versioning, TagResolver tagResolver)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _contextFactory = contextFactory;
        _versioning = versioning;
        _tagResolver = tagResolver;
    }

    public async Task<ErrorOr<BulkAutomationResponse>> Handle(BulkAutomationCommand command, CancellationToken cancellationToken)
    {
        var selector = command.Request.Selector;
        var action = command.Request.Action;

        var selected = await SelectAsync(selector, cancellationToken);
        if (selected.IsError)
            return selected.Errors;

        var prepared = await PrepareAsync(action, cancellationToken);
        if (prepared.IsError)
            return prepared.Errors;

        var items = new List<BulkItemResult>();
        foreach (var automation in selected.Value)
            items.Add(await ApplyAsync(automation, action, prepared.Value, cancellationToken));

        // Um só commit para o lote inteiro; as que falharam não mudaram nada.
        if (items.Any(i => i.Outcome == BulkOutcome.Done))
            await _unitOfWork.CommitAsync(cancellationToken);

        return new BulkAutomationResponse(
            items.Count,
            items.Count(i => i.Outcome == BulkOutcome.Done),
            items.Count(i => i.Outcome == BulkOutcome.Skipped),
            items.Count(i => i.Outcome == BulkOutcome.Failed),
            items);
    }

    private async Task<ErrorOr<List<AutomationAggregate>>> SelectAsync(BulkSelector selector, CancellationToken cancellationToken)
    {
        switch (selector.Kind)
        {
            case BulkSelectorKind.Folder:
                if (await _unitOfWork.FolderRepository.GetByIdAsync(selector.FolderId!.Value, cancellationToken) is null)
                    return OrganizationErrors.FolderNotFound;
                return (await _unitOfWork.AutomationRepository.ListByFolderAsync(selector.FolderId.Value, selector.IncludeSubfolders, cancellationToken)).ToList();
            case BulkSelectorKind.Tag:
                if (await _unitOfWork.TagRepository.GetByIdAsync(selector.TagId!.Value, cancellationToken) is null)
                    return OrganizationErrors.TagNotFound;
                return (await _unitOfWork.AutomationRepository.ListByTagAsync(selector.TagId.Value, cancellationToken)).ToList();
            default:
                return (await _unitOfWork.AutomationRepository.GetManyByIdsAsync(selector.Ids!.Distinct().ToList(), cancellationToken)).ToList();
        }
    }

    /// <summary>O que a ação precisa resolver uma vez só: a pasta de destino ou a etiqueta.</summary>
    private sealed record Prepared(ExtendFile.Noctua.Domain.Modules.Organization.Aggregates.Tag? Tag);

    private async Task<ErrorOr<Prepared>> PrepareAsync(BulkAction action, CancellationToken cancellationToken)
    {
        switch (action.Kind)
        {
            case BulkActionKind.Move:
                if (action.FolderId is { } folderId && await _unitOfWork.FolderRepository.GetByIdAsync(folderId, cancellationToken) is null)
                    return OrganizationErrors.ParentFolderNotFound;
                return new Prepared(null);

            case BulkActionKind.AddTag:
            {
                var name = TagName.Create(action.Tag);
                if (name.IsError)
                    return name.Errors;
                var resolved = await _tagResolver.ResolveAsync([action.Tag], cancellationToken);
                return new Prepared(resolved[name.Value.Normalized]);
            }

            case BulkActionKind.RemoveTag:
            {
                var name = TagName.Create(action.Tag);
                if (name.IsError)
                    return name.Errors;
                var tag = await _unitOfWork.TagRepository.GetByNormalizedNameAsync(name.Value.Normalized, cancellationToken);
                return tag is null ? OrganizationErrors.TagNotFound : new Prepared(tag);
            }

            default:
                return new Prepared(null);
        }
    }

    private async Task<BulkItemResult> ApplyAsync(AutomationAggregate automation, BulkAction action, Prepared prepared, CancellationToken cancellationToken)
    {
        BulkItemResult Done(string? message = null) => new(automation.Id, automation.Name, BulkOutcome.Done, message);
        BulkItemResult Skipped(string message) => new(automation.Id, automation.Name, BulkOutcome.Skipped, message);
        BulkItemResult Failed(IEnumerable<Error> errors)
            => new(automation.Id, automation.Name, BulkOutcome.Failed, string.Join(" ", errors.Select(e => e.Description).Distinct()));

        var now = _clock.UtcNow;
        switch (action.Kind)
        {
            case BulkActionKind.Activate:
            {
                if (automation.Status == AutomationStatus.Active)
                    return Skipped("Já está ativa.");

                // Cada automação passa pela mesma validação de ativação da ativação individual (RN-A05).
                var context = await _contextFactory.BuildActivationAsync(automation, cancellationToken);
                var activated = automation.Activate(context);
                if (activated.IsError)
                    return Failed(activated.Errors);

                await _versioning.RecordActivationAsync(automation, cancellationToken);
                return Done();
            }

            case BulkActionKind.Pause:
            {
                if (automation.Status != AutomationStatus.Active)
                    return Skipped("Não está ativa.");

                // Execuções em andamento terminam sozinhas (RN-A07): o lote nunca cancela.
                var paused = automation.Pause(now);
                return paused.IsError ? Failed(paused.Errors) : Done();
            }

            case BulkActionKind.Move:
            {
                if (automation.FolderId == action.FolderId)
                    return Skipped("Já está nessa pasta.");

                var moved = automation.MoveToFolder(action.FolderId, now);
                return moved.IsError ? Failed(moved.Errors) : Done();
            }

            case BulkActionKind.AddTag:
            {
                var before = _versioning.Snapshot(automation);
                var added = automation.AddTag(prepared.Tag!, now);
                if (added.IsError)
                    return Failed(added.Errors);
                if (!added.Value)
                    return Skipped("Já tem a etiqueta.");

                await _versioning.RecordIfChangedAsync(automation, before, cancellationToken);
                return Done();
            }

            case BulkActionKind.RemoveTag:
            {
                var before = _versioning.Snapshot(automation);
                var removed = automation.RemoveTag(prepared.Tag!.Id, now);
                if (removed.IsError)
                    return Failed(removed.Errors);
                if (!removed.Value)
                    return Skipped("Não tem a etiqueta.");

                await _versioning.RecordIfChangedAsync(automation, before, cancellationToken);
                return Done();
            }

            default:
                return Failed([OrganizationErrors.FolderPathInvalid]);
        }
    }
}
