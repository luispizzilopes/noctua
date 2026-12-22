using System.Text;
using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Callback.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Callback.UseCases;

/// <summary>
/// Recebe o callback de um serviço externo (RN-H36 a RN-H38). Acha a espera pelo <b>hash</b> do token, confere o remetente (RN-H35)
/// <b>antes</b> de consumir (assinatura inválida não queima o token) e consome em um único commit com a retomada da execução: a
/// versão otimista do <c>Run</c> decide quem chega primeiro, então duas chamadas simultâneas retomam uma vez só. Toda rejeição é a mesma
/// <see cref="RunErrors.CallbackRejected"/>: quem chama nunca descobre se a espera existe, expirou, foi consumida ou cancelada.
/// </summary>
public class ReceiveCallbackUseCase : IUseCase
{
    private const int MaxAttempts = 5;
    private const int MaxHeaders = 50;
    private const int MaxHeaderValueLength = 2000;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly RunDefinitionLoader _loader;
    private readonly ISecretResolver _secrets;
    private readonly ILoggerManager _logger;

    public ReceiveCallbackUseCase(IUnitOfWork unitOfWork, IClock clock, RunDefinitionLoader loader, ISecretResolver secrets, ILoggerManager logger)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _loader = loader;
        _secrets = secrets;
        _logger = logger.ForContext<ReceiveCallbackUseCase>();
    }

    public async Task<ErrorOr<Success>> ExecuteAsync(ReceiveCallbackRequest request, CancellationToken cancellationToken = default)
    {
        var hash = CallbackToken.Hash(request.Token ?? string.Empty);

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var run = await _unitOfWork.RunRepository.GetByCallbackTokenHashAsync(hash, cancellationToken);
            var wait = run?.CallbackWaits.FirstOrDefault(w => w.TokenHash == hash);
            var now = _clock.UtcNow;
            if (run is null || wait is null || run.IsFinal || !wait.IsOpen(now))
                return RunErrors.CallbackRejected;

            if (!await SenderIsValidAsync(run, wait, request, cancellationToken))
                return RunErrors.CallbackRejected;

            var received = run.ReceiveCallback(hash, BuildPayload(request, now).ToJson(), now);
            if (received.IsError)
                return RunErrors.CallbackRejected;

            try
            {
                await _unitOfWork.CommitAsync(cancellationToken);
                return Result.Success;
            }
            catch (ConcurrencyConflictException)
            {
                // Outra chamada (ou o cancelamento, ou a aceita da inicial) chegou primeiro: relê a espera e decide de novo (RN-H38).
            }
        }

        return RunErrors.CallbackRejected;
    }

    /// <summary>Sem validação configurada, vale o token. Com ela, o segredo vem do cofre e a comparação é em tempo constante (RN-H35).</summary>
    private async Task<bool> SenderIsValidAsync(Run run, CallbackWait wait, ReceiveCallbackRequest request, CancellationToken cancellationToken)
    {
        var definition = await _loader.LoadAsync(run, cancellationToken);
        if (definition.IsError)
            return false;

        var sender = RunFlow.FindStep(definition.Value, wait.StepKey)?.Callback?.Sender;
        if (sender is null)
            return true;

        var secret = await _secrets.ResolveAsync([sender.SecretName], cancellationToken);
        if (secret.IsError || !secret.Value.TryGetValue(sender.SecretName, out var value))
        {
            _logger.LogWarn("O segredo do remetente do callback da etapa {Step} não está disponível; a chamada foi recusada.", wait.StepKey);
            return false;
        }

        var header = request.Headers.FirstOrDefault(h => string.Equals(h.Key, sender.Header, StringComparison.OrdinalIgnoreCase)).Value;
        return CallbackSignatureVerifier.Verify(sender, header, request.Body, value);
    }

    /// <summary>Corpo como texto e headers com os sensíveis já mascarados (RN-H42).</summary>
    public static CallbackPayload BuildPayload(ReceiveCallbackRequest request, DateTime nowUtc)
    {
        var headers = request.Headers.Take(MaxHeaders).ToDictionary(
            h => h.Key,
            h => Truncate(HttpHeaderPolicy.Display(h.Key, h.Value)),
            StringComparer.OrdinalIgnoreCase);
        var query = request.Query.Take(MaxHeaders).ToDictionary(q => q.Key, q => Truncate(q.Value), StringComparer.Ordinal);

        return new CallbackPayload(Encoding.UTF8.GetString(request.Body), headers, query, nowUtc, request.ContentType);
    }

    private static string Truncate(string text) => text.Length <= MaxHeaderValueLength ? text : text[..MaxHeaderValueLength];
}
