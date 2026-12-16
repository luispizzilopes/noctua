using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Application.Modules.Portability.Services;

namespace ExtendFile.Noctua.Application.Modules.Portability.UseCases.ExportPackage;

public class ExportPackageUseCase : IUseCase
{
    private readonly PortabilityExporter _exporter;

    public ExportPackageUseCase(PortabilityExporter exporter)
    {
        _exporter = exporter;
    }

    public Task<ErrorOr<ExportedFile>> ExecuteAsync(ExportPackageRequest request, CancellationToken cancellationToken = default)
        => _exporter.ExportAsync(request, cancellationToken);
}
