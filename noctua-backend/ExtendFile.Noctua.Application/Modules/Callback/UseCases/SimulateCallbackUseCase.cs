using System.Text;
using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Callback.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Callback.UseCases;

/// <summary>
/// Callback manual, para depurar (RN-H40): entrega à espera o corpo e os headers que o usuário escolheu, dispensa a validação do
/// remetente, <b>consome o token de verdade</b> e fica registrado com o usuário. Sem espera pendente, 409.
/// </summary>
public class SimulateCallbackUseCase : IUseCase
{
    /// <summary>Quem enviou: a instância é de uma pessoa só (RN-P09).</summary>
    public const string ManualUser = "usuário local";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public SimulateCallbackUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<Success>> ExecuteAsync(Guid runId, Guid stepRunId, SimulateCallbackRequest request, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;

        var now = _clock.UtcNow;
        var headers = (request.Headers ?? new Dictionary<string, string>())
            .ToDictionary(h => h.Key, h => HttpHeaderPolicy.Display(h.Key, h.Value), StringComparer.OrdinalIgnoreCase);
        var payload = new CallbackPayload(request.Body ?? string.Empty, headers, new Dictionary<string, string>(), now, request.ContentType);

        var received = run.ReceiveManualCallback(stepRunId, payload.ToJson(), now, ManualUser);
        if (received.IsError)
            return received.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success;
    }

    /// <summary>Tamanho em bytes do corpo escolhido, para o validador respeitar o limite da instância.</summary>
    public static int SizeOf(SimulateCallbackRequest request) => Encoding.UTF8.GetByteCount(request.Body ?? string.Empty);
}
