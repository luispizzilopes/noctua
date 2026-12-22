using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Application.Modules.Portability.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;

namespace ExtendFile.Noctua.Application.Modules.Portability.UseCases.ConfirmImport;

public class ConfirmImportUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly PortabilityImporter _importer;
    private readonly IClock _clock;

    public ConfirmImportUseCase(IUnitOfWork unitOfWork, PortabilityImporter importer, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _importer = importer;
        _clock = clock;
    }

    public async Task<ErrorOr<ImportResultResponse>> ExecuteAsync(
        byte[] content, string analysisHash, IReadOnlyList<ImportDecision> decisions, CancellationToken cancellationToken = default)
    {
        // A pessoa confirma exatamente o que viu: outro conteúdo, outro hash.
        if (!string.Equals(PortabilityReader.HashOf(content), analysisHash?.Trim(), StringComparison.OrdinalIgnoreCase))
            return Error.Validation("analysisHash", "O arquivo é diferente do que foi analisado. Analise de novo antes de confirmar.");

        var planned = await _importer.PlanAsync(content, decisions, cancellationToken);
        if (planned.IsError)
            return planned.Errors;
        var plan = planned.Value;

        foreach (var profile in plan.Profiles.Where(p => p.IsNew))
            await _unitOfWork.ModelProfileRepository.AddAsync(profile.Target, cancellationToken);
        foreach (var board in plan.Boards.Where(b => b.IsNew))
            await _unitOfWork.BoardRepository.AddAsync(board.Target, cancellationToken);

        foreach (var folder in plan.Folders.Where(f => f.IsNew))
            await _unitOfWork.FolderRepository.AddAsync(folder.Target, cancellationToken);

        var created = new List<ImportedItem>();
        var replaced = new List<ImportedItem>();
        foreach (var automation in plan.Automations.OrderBy(a => a.Index))
        {
            var target = automation.Target!;
            if (automation.IsReplace)
            {
                // Substituir mantém o histórico: nova versão (se já foi ativada) e volta a Rascunho para ser revisada (RN-A15).
                var draft = target.ReturnToDraft(_clock.UtcNow);
                if (draft.IsError)
                    return draft.Errors;

                if (target.EverActivated)
                {
                    await _unitOfWork.AutomationRepository.AddVersionAsync(
                        target.RecordVersion(AutomationSnapshots.Serialize(target.ToDocument()), _clock.UtcNow), cancellationToken);
                }

                replaced.Add(new ImportedItem(target.Id, target.Name, target.CurrentVersion));
            }
            else
            {
                if (automation.Folder is { } folder)
                    target.MoveToFolder(folder.Id, _clock.UtcNow);
                await _unitOfWork.AutomationRepository.AddAsync(target, cancellationToken);
                created.Add(new ImportedItem(target.Id, target.Name));
            }
        }

        foreach (var automation in plan.Automations.Where(a => a.EmailIsNew && a.Email is not null))
            await _unitOfWork.AutomationEmailRepository.AddAsync(automation.Email!, cancellationToken);

        // Tudo ou nada: um só commit.
        await _unitOfWork.CommitAsync(cancellationToken);

        return new ImportResultResponse(
            created, replaced,
            plan.Profiles.Where(p => p.IsNew).Select(p => p.Target.Name).ToList(),
            plan.Profiles.Where(p => p.Action == ImportAction.Replace).Select(p => p.Target.Name).ToList(),
            plan.Profiles.Where(p => !p.IsNew && p.Action != ImportAction.Replace).Select(p => p.Target.Name).ToList(),
            plan.Boards.Where(b => b.IsNew).Select(b => b.Target.Name).ToList(),
            plan.Boards.Where(b => !b.IsNew).Select(b => b.Target.Name).ToList(),
            plan.Warnings,
            plan.Folders.Where(f => f.IsNew).Select(f => f.Path).ToList());
    }
}
