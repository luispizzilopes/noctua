using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Application.Modules.Portability.UseCases.AnalyzeImport;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Portability.Commands.AnalyzeImport;

public class AnalyzeImportCommandHandler : IRequestHandler<AnalyzeImportCommand, ErrorOr<ImportAnalysisResponse>>
{
    private readonly AnalyzeImportUseCase _useCase;

    public AnalyzeImportCommandHandler(AnalyzeImportUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ImportAnalysisResponse>> Handle(AnalyzeImportCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Content, cancellationToken);
}
