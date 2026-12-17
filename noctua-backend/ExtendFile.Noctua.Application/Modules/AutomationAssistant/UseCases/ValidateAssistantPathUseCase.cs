using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;

/// <summary>Valida um caminho informado para o assistente e devolve só os fatos (RN-I04).</summary>
public class ValidateAssistantPathUseCase : IUseCase
{
    private readonly AssistantPathService _paths;

    public ValidateAssistantPathUseCase(AssistantPathService paths)
    {
        _paths = paths;
    }

    public Task<ErrorOr<PathFactsResponse>> ExecuteAsync(ValidateAssistantPathRequest request, CancellationToken cancellationToken = default)
        => _paths.InspectAsync(request.Key.Trim(), request.Path, request.Expects, cancellationToken);
}
