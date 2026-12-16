using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Requests.TestClaudeModel;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.TestClaudeModel;

public class TestClaudeModelUseCase : IUseCase
{
    private readonly IClaudeCodeRunner _runner;

    public TestClaudeModelUseCase(IClaudeCodeRunner runner)
    {
        _runner = runner;
    }

    public async Task<ErrorOr<ClaudeModelTestResponse>> ExecuteAsync(TestClaudeModelRequest request, CancellationToken cancellationToken = default)
    {
        var result = await _runner.TestModelAsync(request.Model.Trim(), cancellationToken);
        if (result.IsError)
            return result.Errors;

        return new ClaudeModelTestResponse(result.Value.Accepted, result.Value.EffectiveModel, result.Value.Message);
    }
}
