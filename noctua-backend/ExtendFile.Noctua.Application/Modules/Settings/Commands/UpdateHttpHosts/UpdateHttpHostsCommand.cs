using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateHttpHosts;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Application.Modules.Settings.UseCases.UpdateHttpHosts;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.Commands.UpdateHttpHosts;

public record UpdateHttpHostsCommand(UpdateHttpHostsRequest Request) : IRequest<ErrorOr<HttpHostsResponse>>;

public class UpdateHttpHostsCommandValidator : AbstractValidator<UpdateHttpHostsCommand>
{
    public UpdateHttpHostsCommandValidator()
    {
        RuleFor(x => x.Request.Hosts).NotNull().WithMessage("Envie a lista de hosts.");
    }
}

public class UpdateHttpHostsCommandHandler : IRequestHandler<UpdateHttpHostsCommand, ErrorOr<HttpHostsResponse>>
{
    private readonly UpdateHttpHostsUseCase _useCase;

    public UpdateHttpHostsCommandHandler(UpdateHttpHostsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<HttpHostsResponse>> Handle(UpdateHttpHostsCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
