using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.TestClaudeModel;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.TestClaudeModel;

public class TestClaudeModelCommandHandler : IRequestHandler<TestClaudeModelCommand, ErrorOr<ClaudeModelTestResponse>>
{
    private readonly TestClaudeModelUseCase _testClaudeModelUseCase;

    public TestClaudeModelCommandHandler(TestClaudeModelUseCase testClaudeModelUseCase)
    {
        _testClaudeModelUseCase = testClaudeModelUseCase;
    }

    public Task<ErrorOr<ClaudeModelTestResponse>> Handle(TestClaudeModelCommand command, CancellationToken cancellationToken)
        => _testClaudeModelUseCase.ExecuteAsync(command.Request, cancellationToken);
}
