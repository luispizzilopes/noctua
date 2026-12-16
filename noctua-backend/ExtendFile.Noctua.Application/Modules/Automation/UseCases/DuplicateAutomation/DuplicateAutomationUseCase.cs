using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.DuplicateAutomation;

public class DuplicateAutomationUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;

    public DuplicateAutomationUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var source = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (source is null)
            return AutomationErrors.NotFound;

        // Cópia em Rascunho, sem histórico: identidades novas e nome livre. O modo "sem restrições" não é copiado:
        // exige confirmação dupla de novo (RN-P04).
        var document = source.ToDocument();
        var copy = document with
        {
            Name = await FreeNameAsync(source.Name, cancellationToken),
            Steps = document.Steps?.Select(s => s with { Id = null, Unrestricted = false }).ToList(),
            Triggers = document.Triggers?.Select(t => t with { Id = null }).ToList()
        };

        var rules = await _contextFactory.BuildRulesAsync(copy, cancellationToken);
        var created = AutomationAggregate.Create(copy, rules);
        if (created.IsError)
            return created.Errors;

        await _unitOfWork.AutomationRepository.AddAsync(created.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        var context = await _contextFactory.BuildActivationAsync(created.Value, cancellationToken);
        return AutomationResponse.From(created.Value, created.Value.GetActivationProblems(context));
    }

    private async Task<string> FreeNameAsync(string name, CancellationToken cancellationToken)
    {
        var candidate = name + Defaults.CopySuffix;
        for (var n = 2; await _unitOfWork.AutomationRepository.ExistsByNameAsync(candidate, null, cancellationToken); n++)
            candidate = $"{name} (cópia {n})";

        return candidate;
    }
}
