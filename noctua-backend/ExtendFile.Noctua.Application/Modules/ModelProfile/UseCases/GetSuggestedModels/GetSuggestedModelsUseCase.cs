using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.GetSuggestedModels;

public class GetSuggestedModelsUseCase : IUseCase
{
    private readonly IClaudeCodeRunner _runner;

    public GetSuggestedModelsUseCase(IClaudeCodeRunner runner)
    {
        _runner = runner;
    }

    /// <summary>Não há lista fixa: vem do que o Claude Code instalado aceita (RN-M03). Sem CLI, volta vazia.</summary>
    public async Task<ErrorOr<SuggestedModelsResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
        => new SuggestedModelsResponse(await _runner.ListModelsAsync(cancellationToken));
}
