using System.Security.Cryptography;
using System.Text;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>
/// Etapa do tipo HTTP: não chama o Claude. Monta a requisição (<see cref="HttpRequestBuilder"/>), envia (<see cref="IHttpStepClient"/>)
/// e entrega a resposta como retorno (RN-H01, RN-H08). É o primeiro passo da cadeia e encerra a etapa; nas demais, não faz nada.
/// Falha temporária (timeout, rede, 5xx, 429) repete com espera crescente, respeitando <c>Retry-After</c>; POST e PATCH só repetem
/// se a etapa ligar, com <c>Idempotency-Key</c> estável entre as tentativas (RN-H07).
/// </summary>
public sealed class SendHttpStep : IStepPipelineStep
{
    private readonly HttpRequestBuilder _builder;
    private readonly IHttpStepClient _client;
    private readonly IClock _clock;

    public SendHttpStep(HttpRequestBuilder builder, IHttpStepClient client, IClock clock)
    {
        _builder = builder;
        _client = client;
        _clock = clock;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;
        if (request.Step.ActionType != ActionType.Http)
            return null;

        var http = request.Step.Http;
        if (http is null || string.IsNullOrWhiteSpace(http.Url))
            return StepFailures.Configuration(context, "A etapa HTTP precisa de uma URL.");

        var stepLimit = context.Timeout;
        var timeout = TimeSpan.FromSeconds(http.TimeoutSeconds) < stepLimit ? TimeSpan.FromSeconds(http.TimeoutSeconds) : stepLimit;

        var render = new RenderContext(
            (request.Definition.Variables ?? []).Select(v => v.Name).ToList(),
            request.Variables, request.Item, request.PreviousOutputs, context.LocalNow, new Dictionary<string, string>());
        var key = http.RetryNonIdempotent && http.IsUnsafeToRepeat ? IdempotencyKey(request) : null;

        var built = await _builder.BuildAsync(http, render, context.Masker, timeout, key, cancellationToken);
        if (built.IsError)
            return StepFailures.Configuration(context, context.Masker.Mask(string.Join(" ", built.Errors.Select(e => e.Description))));

        var spec = built.Value;
        context.Log.Add("http-request", new
        {
            attempt = request.Attempt, method = spec.Method.ToString().ToUpperInvariant(), host = spec.Host, url = spec.DisplayUrl,
            headers = spec.DisplayHeaders, body = Truncate(spec.DisplayBody)
        });

        var sent = await _client.SendAsync(spec, cancellationToken);
        if (sent.Failure is { } transport)
        {
            context.Log.Add("http-error", new { attempt = request.Attempt, error = transport.Error.ToString(), message = context.Masker.Mask(transport.Message) });
            var stepTimedOut = transport.Error == HttpTransportError.Timeout && stepLimit <= TimeSpan.FromSeconds(http.TimeoutSeconds);
            return Fail(context, http, HttpFailureClassifier.ClassifyError(transport.Error, transport.Message), stepTimedOut);
        }

        var response = sent.Response!;
        context.Log.Add("http-response", new
        {
            attempt = request.Attempt, status = response.Status, durationMs = response.DurationMs,
            headers = HttpHeaderPolicy.Display(response.Headers).Select(h => h with { Value = context.Masker.Mask(h.Value) }),
            body = Truncate(context.Masker.Mask(response.Body))
        });

        var failure = HttpFailureClassifier.ClassifyStatus(response.Status, http.AcceptedStatuses, response.Header("Retry-After"), _clock.UtcNow);
        if (failure is not null)
            return Fail(context, http, failure, stepTimedOut: false);

        var result = HttpStepResultBuilder.Build(spec, response, http, context.ReturnFields, request.Step.Key, request.Definition, context.Masker);
        if (result.Problem is not null)
            return StepFailures.Failed(context, new StepFailure(FailureKind.InvalidOutput, $"Retorno inválido: {result.Problem}"));

        return StepOutcome.Succeeded(new StepOutput(result.Summary, result.Fields.ToJsonString()), context.BuildDetails());
    }

    private StepOutcome Fail(StepExecutionContext context, StepHttp http, HttpFailure failure, bool stepTimedOut)
    {
        var message = context.Masker.Mask(failure.Message);

        switch (failure.Class)
        {
            case HttpFailureClass.Configuration:
                return StepFailures.Configuration(context, message);

            case HttpFailureClass.Permanent:
                return StepFailures.Failed(context, new StepFailure(FailureKind.Permanent, message));
        }

        if (stepTimedOut)
            return StepFailures.Failed(context, new StepFailure(FailureKind.Timeout, $"Tempo esgotado: a etapa passou do tempo máximo. {message}"));

        if (http.IsUnsafeToRepeat && !http.RetryNonIdempotent)
            return StepFailures.Failed(context, new StepFailure(
                FailureKind.Temporary, $"{message} A requisição {http.Method.ToString().ToUpperInvariant()} não é repetida: ligue a repetição na etapa para isso.", RetryLimit: 0));

        if (failure.GiveUp)
            return StepFailures.Failed(context, new StepFailure(
                FailureKind.Temporary, $"{message} O servidor pediu uma espera maior que {HttpFailureClassifier.RetryAfterCeiling.TotalMinutes:0} minutos.", RetryLimit: 0));

        return StepFailures.Failed(context, new StepFailure(
            FailureKind.Temporary, message, RetryAfterUtc: failure.Wait is { } wait ? _clock.UtcNow + wait : null));
    }

    /// <summary>Estável entre as tentativas da mesma etapa (e do mesmo item) e diferente entre execuções (RN-H07).</summary>
    private static string IdempotencyKey(StepExecutionRequest request)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{request.RunId:N}:{request.Step.Key}:{request.ItemIndex}"));
        return "noctua-" + Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }

    private static string? Truncate(string? text)
        => text is { Length: > 2000 } ? text[..2000] + "…" : text;
}
