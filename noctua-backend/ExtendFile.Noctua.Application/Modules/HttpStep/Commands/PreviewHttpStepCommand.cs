using ErrorOr;
using ExtendFile.Noctua.Application.Modules.HttpStep.Requests;
using ExtendFile.Noctua.Application.Modules.HttpStep.Responses;
using ExtendFile.Noctua.Application.Modules.HttpStep.UseCases;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.HttpStep.Commands;

/// <summary>Testa uma requisição sem salvar a etapa e sem criar execução (RN-H14).</summary>
public record PreviewHttpStepCommand(HttpStepPreviewRequest Request) : IRequest<ErrorOr<HttpStepPreviewResponse>>;

public class PreviewHttpStepCommandValidator : AbstractValidator<PreviewHttpStepCommand>
{
    public PreviewHttpStepCommandValidator()
    {
        RuleFor(x => x.Request.Http).NotNull().WithMessage("Informe a requisição a testar.");
    }
}

public class PreviewHttpStepCommandHandler : IRequestHandler<PreviewHttpStepCommand, ErrorOr<HttpStepPreviewResponse>>
{
    private readonly PreviewHttpStepUseCase _useCase;

    public PreviewHttpStepCommandHandler(PreviewHttpStepUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<HttpStepPreviewResponse>> Handle(PreviewHttpStepCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
