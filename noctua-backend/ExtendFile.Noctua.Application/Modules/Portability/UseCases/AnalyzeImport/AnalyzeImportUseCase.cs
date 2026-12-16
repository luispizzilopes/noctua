using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Application.Modules.Portability.Services;

namespace ExtendFile.Noctua.Application.Modules.Portability.UseCases.AnalyzeImport;

public class AnalyzeImportUseCase : IUseCase
{
    private readonly PortabilityImporter _importer;

    public AnalyzeImportUseCase(PortabilityImporter importer)
    {
        _importer = importer;
    }

    public async Task<ErrorOr<ImportAnalysisResponse>> ExecuteAsync(byte[] content, CancellationToken cancellationToken = default)
    {
        // Nada é gravado: o plano é descartado e o UnitOfWork nunca recebe commit.
        var plan = await _importer.PlanAsync(content, decisions: null, cancellationToken);
        return plan.IsError ? plan.Errors : ImportSummaryBuilder.Build(plan.Value);
    }
}
