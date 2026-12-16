using Asp.Versioning;
using ErrorOr;
using ExtendFile.Noctua.Presentation.Extensions;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Endpoints existentes só nos testes, para exercitar o pipeline HTTP completo.</summary>
[Route("api/v{version:apiVersion}/test")]
[ApiVersion("1.0")]
[ApiController]
public class TestEndpointsController : ControllerBase
{
    private readonly IMediator _mediator;

    public TestEndpointsController(IMediator mediator) => _mediator = mediator;

    [HttpPost("validate")]
    public async Task<IActionResult> Validate([FromBody] TestCreateRequest request)
        => (await _mediator.Send(new TestCreateCommand(request))).ToActionResult(this);

    [HttpGet("error/{kind}")]
    public async Task<IActionResult> Error(string kind)
        => (await _mediator.Send(new TestErrorQuery(kind))).ToActionResult(this);
}

public record TestCreateRequest(string? Name, int Priority);

public record TestCreateCommand(TestCreateRequest Request) : IRequest<ErrorOr<Success>>;

public class TestCreateCommandValidator : AbstractValidator<TestCreateCommand>
{
    public TestCreateCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().WithMessage("O nome é obrigatório.");
        RuleFor(x => x.Request.Priority).InclusiveBetween(1, 3).WithMessage("A prioridade deve estar entre 1 e 3.");
    }
}

public class TestCreateCommandHandler : IRequestHandler<TestCreateCommand, ErrorOr<Success>>
{
    public static int Calls;

    public Task<ErrorOr<Success>> Handle(TestCreateCommand request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref Calls);
        return Task.FromResult<ErrorOr<Success>>(Result.Success);
    }
}

public record TestErrorQuery(string Kind) : IRequest<ErrorOr<string>>;

public class TestErrorQueryHandler : IRequestHandler<TestErrorQuery, ErrorOr<string>>
{
    public Task<ErrorOr<string>> Handle(TestErrorQuery request, CancellationToken cancellationToken)
    {
        ErrorOr<string> result = request.Kind switch
        {
            "not-found" => Error.NotFound("Automation.NotFound", "Automação não encontrada."),
            "conflict" => Error.Conflict("Automation.NameInUse", "Já existe uma automação com esse nome."),
            "boom" => throw new InvalidOperationException("segredo interno que não pode vazar"),
            "too-large" => throw new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge),
            "malformed" => throw new BadHttpRequestException("Corpo ilegível.", StatusCodes.Status400BadRequest),
            _ => "ok"
        };
        return Task.FromResult(result);
    }
}
