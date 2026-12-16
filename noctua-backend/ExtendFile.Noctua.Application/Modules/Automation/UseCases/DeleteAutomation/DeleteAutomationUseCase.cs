using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Requests;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.DeleteAutomation;

public class DeleteAutomationUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public DeleteAutomationUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<Deleted>> ExecuteAsync(Guid id, DeleteAutomationRequest request, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        // Ainda não há execuções: quando houver, execução em andamento impede a exclusão (RN-A11).
        if (request.KeepHistory == true)
        {
            // Exclusão lógica: some das listagens; execuções e tarefas seguem consultáveis com o nome original.
            automation.MarkDeleted(_clock.UtcNow);
        }
        else
        {
            foreach (var card in await _unitOfWork.CardRepository.GetByAutomationAsync(id, cancellationToken))
            {
                card.MarkDeleted();
                _unitOfWork.CardRepository.Remove(card);
            }

            foreach (var item in await _unitOfWork.TodoItemRepository.GetByAutomationAsync(id, cancellationToken))
            {
                item.MarkDeleted();
                _unitOfWork.TodoItemRepository.Remove(item);
            }

            _unitOfWork.AutomationRepository.Remove(automation);
        }

        await _unitOfWork.CommitAsync(cancellationToken);

        return Result.Deleted;
    }
}
