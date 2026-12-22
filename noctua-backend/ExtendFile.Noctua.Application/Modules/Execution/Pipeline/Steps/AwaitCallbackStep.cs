using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>
/// Etapa do tipo HTTP com callback: não chama o Claude. Em duas passagens pela fila (ADR-14):
/// <b>envio</b> (a espera já existe, criada pelo motor antes desta passagem; envia a requisição inicial com o token e confere
/// "aceita") e <b>recebido</b> (a execução voltou porque o serviço chamou; lê o que chegou e conclui). Entre as duas, a execução fica
/// Aguardando, sem vaga (RN-H32). A resposta da inicial só confere o critério de "aceita" e nunca é reenviada depois disso (RN-H31).
/// O token é derivado da espera e registrado no mascarador antes de qualquer log (RN-H44).
/// </summary>
public sealed class AwaitCallbackStep : IStepPipelineStep
{
    public const string CallbackPath = "/api/v1/callbacks/";

    private readonly HttpRequestBuilder _builder;
    private readonly IHttpStepClient _client;
    private readonly IClock _clock;
    private readonly ICallbackKeyProvider _keys;
    private readonly ILocalEndpoint _local;
    private readonly IUnitOfWork _unitOfWork;

    public AwaitCallbackStep(
        HttpRequestBuilder builder, IHttpStepClient client, IClock clock, ICallbackKeyProvider keys, ILocalEndpoint local, IUnitOfWork unitOfWork)
    {
        _builder = builder;
        _client = client;
        _clock = clock;
        _keys = keys;
        _local = local;
        _unitOfWork = unitOfWork;
    }

    /// <summary>O endereço que o serviço chama: a URL pública base, se houver, senão o endereço local (RN-H37).</summary>
    public static string UrlFor(string baseUrl, string token) => baseUrl.TrimEnd('/') + CallbackPath + token;

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;
        if (request.Step.ActionType != ActionType.HttpCallback)
            return null;

        var callback = request.Step.Callback;
        if (callback is null || string.IsNullOrWhiteSpace(callback.Request.Url))
            return StepFailures.Configuration(context, "A etapa de callback precisa da URL da requisição.");

        if (request.Callback is not { } state)
            return StepFailures.Configuration(context, "A espera do callback desta etapa não foi aberta.");

        var token = CallbackToken.Derive(_keys.GetKey(), state.WaitId);
        context.Masker.Register(token);

        return state.Accepted
            ? Receive(context, callback, state)
            : await SendAsync(context, callback, token, cancellationToken);
    }

    // ---------- envio (a inicial)

    private async Task<StepOutcome> SendAsync(StepExecutionContext context, StepCallback callback, string token, CancellationToken cancellationToken)
    {
        var request = context.Request;
        var http = callback.Request;

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var baseUrl = settings.CallbackConfig.PublicBaseUrl ?? _local.BaseUrl;

        var render = new RenderContext(
            (request.Definition.Variables ?? []).Select(v => v.Name).ToList(),
            request.Variables, request.Item, request.PreviousOutputs, context.LocalNow, new Dictionary<string, string>(),
            CallbackUrl: UrlFor(baseUrl, token), CallbackToken: token);

        var own = TimeSpan.FromSeconds(http.TimeoutSeconds);
        var timeout = own < context.Timeout ? own : context.Timeout;
        var key = http.RetryNonIdempotent && http.IsUnsafeToRepeat ? IdempotencyKey(request) : null;

        var built = await _builder.BuildAsync(http, render, context.Masker, timeout, key, cancellationToken);
        if (built.IsError)
            return StepFailures.Configuration(context, context.Masker.Mask(string.Join(" ", built.Errors.Select(e => e.Description))));

        var spec = built.Value;
        context.Log.Add("callback-request", new
        {
            attempt = request.Attempt, method = spec.Method.ToString().ToUpperInvariant(), host = spec.Host, url = spec.DisplayUrl,
            headers = spec.DisplayHeaders, body = Truncate(spec.DisplayBody)
        });

        var sent = await _client.SendAsync(spec, cancellationToken);
        if (sent.Failure is { } transport)
        {
            context.Log.Add("callback-request-error", new { error = transport.Error.ToString(), message = context.Masker.Mask(transport.Message) });
            return FailInitial(context, http, HttpFailureClassifier.ClassifyError(transport.Error, transport.Message));
        }

        var response = sent.Response!;
        context.Log.Add("callback-request-response", new
        {
            status = response.Status, durationMs = response.DurationMs, body = Truncate(context.Masker.Mask(response.Body))
        });

        var failure = HttpFailureClassifier.ClassifyStatus(response.Status, http.AcceptedStatuses, response.Header("Retry-After"), _clock.UtcNow);
        if (failure is not null)
            return FailInitial(context, http, failure);

        // Aceita: a espera começa e a inicial nunca mais é reenviada (RN-H31). A resposta só fica no log, mascarada.
        return StepOutcome.WaitForCallback(context.BuildDetails());
    }

    private StepOutcome FailInitial(StepExecutionContext context, StepHttp http, HttpFailure failure)
    {
        var message = context.Masker.Mask(failure.Message);
        switch (failure.Class)
        {
            case HttpFailureClass.Configuration:
                return StepFailures.Configuration(context, message);
            case HttpFailureClass.Permanent:
                return StepFailures.Failed(context, new StepFailure(FailureKind.Permanent, message));
        }

        // POST e PATCH só repetem com a opção ligada: o servidor pode já ter recebido a inicial (RN-H07).
        if (http.IsUnsafeToRepeat && !http.RetryNonIdempotent)
            return StepFailures.Failed(context, new StepFailure(
                FailureKind.Temporary, $"{message} A requisição {http.Method.ToString().ToUpperInvariant()} não é repetida: ligue a repetição na etapa para isso.", RetryLimit: 0));

        return StepFailures.Failed(context, new StepFailure(
            FailureKind.Temporary, message, RetryAfterUtc: failure.Wait is { } wait ? _clock.UtcNow + wait : null));
    }

    // ---------- recebido

    private StepOutcome Receive(StepExecutionContext context, StepCallback callback, CallbackState state)
    {
        // O prazo venceu e a ação é seguir: a etapa conclui sem resposta (RN-H32).
        if (state.Status == CallbackStatus.Expired)
            return NoAnswer(context);

        var payload = CallbackPayload.FromJson(state.PayloadJson);
        if (state.Status != CallbackStatus.Consumed || payload is null)
            return StepFailures.Failed(context, new StepFailure(
                FailureKind.Permanent, "O conteúdo do callback não está mais disponível (a retenção do log o apagou ou a espera foi cancelada)."));

        var snapshot = new HttpResponseSnapshot(200, [], payload.Body ?? string.Empty, payload.ContentType, 0);
        var body = HttpStepResultBuilder.ParseBody(snapshot, context.Masker);
        var text = body is JsonValue v && v.TryGetValue<string>(out var s) ? s : body?.ToJsonString() ?? string.Empty;
        var snippet = text.Length <= CallbackWait.SummaryMaxLength ? text : text[..(CallbackWait.SummaryMaxLength - 1)].TrimEnd() + "…";

        var headers = new JsonObject();
        foreach (var header in payload.Headers)
            headers[header.Key] = context.Masker.Mask(HttpHeaderPolicy.Display(header.Key, header.Value));
        var query = new JsonObject();
        foreach (var item in payload.Query)
            query[item.Key] = context.Masker.Mask(item.Value);

        var by = state.ReceivedManually ? $" (enviado manualmente por {state.ReceivedBy})" : string.Empty;
        context.Log.Add("callback-received", new
        {
            manual = state.ReceivedManually, by = state.ReceivedBy, receivedAtUtc = payload.ReceivedAtUtc,
            headers, query, body = Truncate(text)
        });

        // Condição de falha: o serviço avisou que deu errado (RN-H34).
        if (CallbackEvaluator.Failed(callback, payload, body))
            return StepFailures.Failed(context, new StepFailure(FailureKind.Permanent, $"O serviço informou falha no callback{by}: {snippet}"));

        var fields = new JsonObject
        {
            ["cabecalhos"] = headers,
            ["query"] = query,
            ["recebido_em"] = payload.ReceivedAtUtc.ToString("O", CultureInfo.InvariantCulture),
            ["sem_resposta"] = false
        };

        foreach (var field in context.ReturnFields)
        {
            if (body is not JsonObject root)
                return Invalid(context, "O corpo do callback não é um objeto JSON, então os campos de retorno não puderam ser lidos (corpo).");

            if (!root.TryGetPropertyValue(field.Name, out var value) || value is null)
                return Invalid(context, $"Falta o campo \"{field.Name}\" no corpo do callback (corpo.{field.Name}).");

            var wrong = StepResultContract.Check(field, value);
            if (wrong is not null)
                return Invalid(context, $"{wrong.TrimEnd('.')} (corpo.{field.Name}).");

            fields[field.Name] = value.DeepClone();
        }

        if (callback.StoreBody || HttpStepResultBuilder.IsBodyUsedLater(context.Request.Definition, context.Request.Step.Key))
        {
            if (text.Length > HttpStepResultBuilder.StoredBodyMaxLength)
            {
                fields["corpo"] = text[..HttpStepResultBuilder.StoredBodyMaxLength];
                fields["corpo_truncado"] = true;
            }
            else
            {
                fields["corpo"] = body?.DeepClone();
            }
        }

        // O retorno padrão mora junto dos campos: {etapas.x.conteudo} e {etapas.x.artefatos} funcionam como nas demais etapas.
        fields["conteudo"] = snippet;
        fields["artefatos"] = new JsonObject();

        var summary = $"Callback recebido{by}" + (snippet.Length > 0 ? $". {snippet}" : ".");
        return StepOutcome.Succeeded(new StepOutput(summary, fields.ToJsonString()), context.BuildDetails());
    }

    private static StepOutcome Invalid(StepExecutionContext context, string problem)
        => StepFailures.Failed(context, new StepFailure(FailureKind.InvalidOutput, $"Retorno inválido: {problem}"));

    private static StepOutcome NoAnswer(StepExecutionContext context)
    {
        const string text = "Prazo do callback esgotado sem que o serviço chamasse.";
        var fields = new JsonObject
        {
            ["sem_resposta"] = true,
            ["conteudo"] = text,
            ["artefatos"] = new JsonObject()
        };
        return StepOutcome.Succeeded(new StepOutput($"Sem resposta: {text}", fields.ToJsonString()), context.BuildDetails());
    }

    /// <summary>Estável entre as tentativas da mesma etapa (e do mesmo item) e diferente entre execuções (RN-H07).</summary>
    private static string IdempotencyKey(StepExecutionRequest request)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{request.RunId:N}:{request.Step.Key}:{request.ItemIndex}"));
        return "noctua-" + Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }

    private static string? Truncate(string? text) => text is { Length: > 2000 } ? text[..2000] + "…" : text;
}
