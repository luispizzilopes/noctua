using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Application.Modules.Portability.UseCases.ExportPackage;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Portability.Queries.ExportPackage;

public class ExportPackageQueryHandler : IRequestHandler<ExportPackageQuery, ErrorOr<ExportedFile>>
{
    private readonly ExportPackageUseCase _useCase;

    public ExportPackageQueryHandler(ExportPackageUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ExportedFile>> Handle(ExportPackageQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Request, cancellationToken);
}
