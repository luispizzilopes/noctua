using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Application.Modules.Portability.UseCases.ConfirmImport;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Portability.Commands.ConfirmImport;

public class ConfirmImportCommandHandler : IRequestHandler<ConfirmImportCommand, ErrorOr<ImportResultResponse>>
{
    private readonly ConfirmImportUseCase _useCase;

    public ConfirmImportCommandHandler(ConfirmImportUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ImportResultResponse>> Handle(ConfirmImportCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Content, command.AnalysisHash, command.Decisions, cancellationToken);
}
