using System.Text.Json.Nodes;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>
/// Etapa do tipo HTTP com polling: não chama o Claude. Cada passagem pela fila faz <b>uma</b> coisa, conforme a fase guardada
/// na passagem pela etapa: enviar a requisição inicial (uma única vez) ou enviar <b>uma</b> consulta e avaliá-la (RN-H16 a RN-H23).
/// Uma consulta sem decisão devolve <see cref="StepOutcomeKind.Waiting"/>: o motor estaciona a execução até a próxima, sem vaga.
/// Falha de consulta não passa pela nova tentativa da etapa (RN-H22), porque repetir a etapa reenviaria a requisição inicial;
/// só a requisição inicial segue RN-E06.
/// </summary>
public sealed class PollHttpStep : IStepPipelineStep
{
    private readonly HttpRequestBuilder _builder;
    private readonly IHttpStepClient _client;
    private readonly IClock _clock;

    public PollHttpStep(HttpRequestBuilder builder, IHttpStepClient client, IClock clock)
    {
        _builder = builder;
        _client = client;
        _clock = clock;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;
        if (request.Step.ActionType != ActionType.HttpPolling)
            return null;

        var polling = request.Step.Polling;
        if (polling is null || string.IsNullOrWhiteSpace(polling.Poll.Url))
            return StepFailures.Configuration(context, "A etapa de polling precisa da URL da consulta.");

        var state = request.Poll ?? PollState.Start;
        if (state.Phase == PollPhase.Initial)
        {
            var initial = await SendInitialAsync(context, polling, state, cancellationToken);
            if (initial.Outcome is not null || polling.Initial is not null)
                return initial.Outcome;

            state = initial.State!;
        }

        return await PollAsync(context, polling, state, cancellationToken);
    }

    // ---------- fase inicial

    private sealed record InitialResult(StepOutcome? Outcome, PollState? State);

    private async Task<InitialResult> SendInitialAsync(
        StepExecutionContext context, StepPolling polling, PollState state, CancellationToken cancellationToken)
    {
        var request = context.Request;
        var now = _clock.UtcNow;

        if (polling.Initial is not { } initial)
            return new InitialResult(null, state with { Phase = PollPhase.Polling, DeadlineAtUtc = now + polling.Deadline });

        if (string.IsNullOrWhiteSpace(initial.Url))
            return new InitialResult(StepFailures.Configuration(context, "A requisição inicial do polling precisa de uma URL."), null);

        var timeout = Timeout(initial, context);
        var key = initial.RetryNonIdempotent && initial.IsUnsafeToRepeat ? IdempotencyKey(request) : null;
        var built = await _builder.BuildAsync(initial, RenderContext(context, null), context.Masker, timeout, key, cancellationToken);
        if (built.IsError)
            return new InitialResult(StepFailures.Configuration(context, context.Masker.Mask(string.Join(" ", built.Errors.Select(e => e.Description)))), null);

        var spec = built.Value;
        context.Log.Add("poll-initial-request", new
        {
            attempt = request.Attempt, method = spec.Method.ToString().ToUpperInvariant(), host = spec.Host, url = spec.DisplayUrl,
            headers = spec.DisplayHeaders, body = Truncate(spec.DisplayBody)
        });

        var sent = await _client.SendAsync(spec, cancellationToken);
        if (sent.Failure is { } transport)
        {
            context.Log.Add("poll-initial-error", new { error = transport.Error.ToString(), message = context.Masker.Mask(transport.Message) });
            return new InitialResult(FailInitial(context, initial, HttpFailureClassifier.ClassifyError(transport.Error, transport.Message)), null);
        }

        var response = sent.Response!;
        context.Log.Add("poll-initial-response", new
        {
            status = response.Status, durationMs = response.DurationMs, body = Truncate(context.Masker.Mask(response.Body))
        });

        var failure = HttpFailureClassifier.ClassifyStatus(response.Status, initial.AcceptedStatuses, response.Header("Retry-After"), _clock.UtcNow);
        if (failure is not null)
            return new InitialResult(FailInitial(context, initial, failure), null);

        var (stored, truncated) = StoreInitialResponse(response, context.Masker);
        var ended = _clock.UtcNow;
        var next = state with
        {
            Phase = PollPhase.Polling,
            DeadlineAtUtc = ended + polling.Deadline,
            LastPollEndedAtUtc = ended,
            InitialResponse = stored,
            InitialResponseTruncated = truncated
        };

        // Com requisição inicial, a primeira consulta espera um intervalo: o serviço acabou de aceitar o trabalho.
        var nextAt = Earliest(ended + polling.Interval, next.DeadlineAtUtc!.Value);
        return new InitialResult(StepOutcome.WaitForPoll(new PollReport(next), nextAt), next);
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
                FailureKind.Temporary, $"{message} A requisição inicial {http.Method.ToString().ToUpperInvariant()} não é repetida: ligue a repetição na etapa para isso.", RetryLimit: 0));

        return StepFailures.Failed(context, new StepFailure(
            FailureKind.Temporary, message, RetryAfterUtc: failure.Wait is { } wait ? _clock.UtcNow + wait : null));
    }

    private static (string Json, bool Truncated) StoreInitialResponse(HttpResponseSnapshot response, ISecretMasker masker)
    {
        var headers = new JsonObject();
        foreach (var header in HttpHeaderPolicy.Display(response.Headers))
            headers[header.Name] = masker.Mask(header.Value);

        var body = HttpStepResultBuilder.ParseBody(response, masker);
        var stored = new JsonObject { ["status"] = response.Status, ["cabecalhos"] = headers, ["corpo"] = body };
        var json = stored.ToJsonString();
        if (json.Length <= StepPolling.InitialResponseMaxBytes)
            return (json, false);

        // Acima de 64 KB o corpo vira um trecho de texto, marcado como truncado (uma consulta que dependa dele falha com erro claro).
        var text = body?.ToJsonString() ?? string.Empty;
        stored["corpo"] = text[..Math.Min(text.Length, StepPolling.InitialResponseMaxBytes / 2)];
        stored["corpo_truncado"] = true;
        return (stored.ToJsonString(), true);
    }

    // ---------- fase de consulta

    private async Task<StepOutcome> PollAsync(
        StepExecutionContext context, StepPolling polling, PollState state, CancellationToken cancellationToken)
    {
        var request = context.Request;
        var now = _clock.UtcNow;
        var deadline = state.DeadlineAtUtc ?? now + polling.Deadline;

        if (state.Attempts >= polling.MaxAttempts || deadline <= now)
            return Expire(context, polling, state, deadline, now);

        JsonNode? initialResponse = state.InitialResponse is { } json ? JsonNode.Parse(json) : null;
        var timeout = Timeout(polling.Poll, context);
        var built = await _builder.BuildAsync(polling.Poll, RenderContext(context, initialResponse), context.Masker, timeout, null, cancellationToken);
        if (built.IsError)
        {
            var truncated = state.InitialResponseTruncated ? " A resposta da requisição inicial passou de 64 KB e foi truncada." : string.Empty;
            return StepFailures.Configuration(context, context.Masker.Mask(string.Join(" ", built.Errors.Select(e => e.Description))) + truncated);
        }

        var spec = built.Value;
        var number = state.Attempts + 1;
        var started = _clock.UtcNow;
        context.Log.Add("poll-request", new
        {
            attempt = number, method = spec.Method.ToString().ToUpperInvariant(), host = spec.Host, url = spec.DisplayUrl,
            headers = spec.DisplayHeaders, body = Truncate(spec.DisplayBody)
        });

        var sent = await _client.SendAsync(spec, cancellationToken);
        var ended = _clock.UtcNow;
        var elapsed = (long)(ended - started).TotalMilliseconds;

        if (sent.Failure is { } transport)
        {
            var message = context.Masker.Mask(transport.Message);
            context.Log.Add("poll-error", new { attempt = number, error = transport.Error.ToString(), message });
            var failure = HttpFailureClassifier.ClassifyError(transport.Error, transport.Message);
            var record = new PollAttemptRecord(started, elapsed, null, PollAttemptResult.Error, message);
            return failure.Class switch
            {
                HttpFailureClass.Configuration => FailPoll(context, state, record, number, ended, FailureKind.Configuration, message),
                HttpFailureClass.Permanent => FailPoll(context, state, record, number, ended, FailureKind.Permanent, message),
                _ => TemporaryFailure(context, polling, state, record, number, ended, deadline, message, null)
            };
        }

        var response = sent.Response!;
        var shown = Summary(response, context.Masker);
        context.Log.Add("poll-response", new
        {
            attempt = number, status = response.Status, durationMs = response.DurationMs,
            headers = HttpHeaderPolicy.Display(response.Headers).Select(h => h with { Value = context.Masker.Mask(h.Value) }),
            body = Truncate(context.Masker.Mask(response.Body))
        });

        var status = HttpFailureClassifier.ClassifyStatus(response.Status, polling.Poll.AcceptedStatuses, response.Header("Retry-After"), ended);
        if (status is { Class: HttpFailureClass.Temporary })
        {
            var message = context.Masker.Mask(status.Message);
            var wait = status.GiveUp ? HttpFailureClassifier.RetryAfterCeiling : status.Wait;
            var record = new PollAttemptRecord(started, response.DurationMs, response.Status, PollAttemptResult.Error, shown);
            return TemporaryFailure(context, polling, state, record, number, ended, deadline, message, wait);
        }

        if (status is not null)
        {
            var record = new PollAttemptRecord(started, response.DurationMs, response.Status, PollAttemptResult.Error, shown);
            var message = context.Masker.Mask($"A consulta recebeu {response.Status}, fora do critério de sucesso da etapa: verifique a URL e as credenciais da consulta.");
            return FailPoll(context, state, record, number, ended, FailureKind.Configuration, message);
        }

        // Resposta aceita: zera a contagem de falhas e avalia as condições (RN-H19, RN-H22).
        var body = HttpStepResultBuilder.ParseBody(response, context.Masker);
        var headers = response.Headers.GroupBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => context.Masker.Mask(g.First().Value), StringComparer.OrdinalIgnoreCase);
        var decision = PollEvaluator.Decide(polling, new PollResponse(response.Status, headers, body));

        var current = state with
        {
            Phase = PollPhase.Polling, Attempts = number, ConsecutiveFailures = 0, DeadlineAtUtc = deadline, LastPollEndedAtUtc = ended
        };

        switch (decision)
        {
            case PollDecision.Failure:
            {
                var record = new PollAttemptRecord(started, response.DurationMs, response.Status, PollAttemptResult.Failure, shown);
                var message = $"Condição de falha atendida na consulta {number}: {shown}";
                return StepFailures.Failed(context, new StepFailure(FailureKind.Permanent, message)) with { Poll = new PollReport(current, record) };
            }

            case PollDecision.Success:
            {
                var record = new PollAttemptRecord(started, response.DurationMs, response.Status, PollAttemptResult.Success, shown);
                var result = HttpStepResultBuilder.Build(spec, response, polling.Poll, context.ReturnFields, request.Step.Key, request.Definition, context.Masker);
                if (result.Problem is not null)
                    return StepFailures.Failed(context, new StepFailure(FailureKind.InvalidOutput, $"Retorno inválido: {result.Problem}"))
                        with { Poll = new PollReport(current, record) };

                var total = (long)(ended - (deadline - polling.Deadline)).TotalMilliseconds;
                result.Fields["duracao_ms"] = total;
                result.Fields["consultas"] = number;
                result.Fields["sem_resposta"] = false;
                return StepOutcome.Succeeded(new StepOutput(result.Summary, result.Fields.ToJsonString()), context.BuildDetails())
                    .WithPoll(new PollReport(current, record));
            }
        }

        var undecided = new PollAttemptRecord(started, response.DurationMs, response.Status, PollAttemptResult.NoDecision, shown);
        var retryAfter = response.Status is 429 or 503 ? HttpFailureClassifier.ParseRetryAfter(response.Header("Retry-After"), ended) : null;
        return Schedule(context, polling, current, undecided, ended, deadline, PollEvaluator.NextDelay(polling, number, retryAfter));
    }

    /// <summary>Erro de rede, timeout, 5xx ou 429: conta como falha consecutiva e tenta de novo na consulta seguinte (RN-H22).</summary>
    private StepOutcome TemporaryFailure(
        StepExecutionContext context, StepPolling polling, PollState state, PollAttemptRecord record, int number, DateTime ended,
        DateTime deadline, string message, TimeSpan? retryAfter)
    {
        var failures = state.ConsecutiveFailures + 1;
        var current = state with
        {
            Phase = PollPhase.Polling, Attempts = number, ConsecutiveFailures = failures, DeadlineAtUtc = deadline, LastPollEndedAtUtc = ended
        };

        if (failures >= polling.MaxConsecutiveFailures)
        {
            var text = $"{failures} falhas consecutivas nas consultas (a última: {message}). A requisição inicial não é reenviada.";
            return StepFailures.Failed(context, new StepFailure(FailureKind.Permanent, text)) with { Poll = new PollReport(current, record) };
        }

        return Schedule(context, polling, current, record, ended, deadline, PollEvaluator.NextDelay(polling, failures, retryAfter));
    }

    private StepOutcome FailPoll(
        StepExecutionContext context, PollState state, PollAttemptRecord record, int number, DateTime ended, FailureKind kind, string message)
    {
        var current = state with { Attempts = number, LastPollEndedAtUtc = ended };
        var failure = kind == FailureKind.Configuration
            ? StepFailures.Configuration(context, message)
            : StepFailures.Failed(context, new StepFailure(kind, message));
        return failure with { Poll = new PollReport(current, record) };
    }

    /// <summary>Próxima consulta: depois do atraso, mas nunca depois do prazo, para a espera expirar na hora certa; no máximo de consultas, expira já.</summary>
    private StepOutcome Schedule(
        StepExecutionContext context, StepPolling polling, PollState current, PollAttemptRecord record, DateTime ended, DateTime deadline, TimeSpan delay)
    {
        if (current.Attempts >= polling.MaxAttempts || deadline <= ended)
            return Expire(context, polling, current, deadline, ended, record);

        var nextAt = Earliest(ended + delay, deadline);
        return StepOutcome.WaitForPoll(new PollReport(current, record), nextAt);
    }

    private StepOutcome Expire(
        StepExecutionContext context, StepPolling polling, PollState state, DateTime deadline, DateTime now, PollAttemptRecord? last = null)
    {
        var report = new PollReport(state, last);
        var byDeadline = deadline <= now;
        var reason = byDeadline ? "prazo da espera esgotado" : "máximo de consultas atingido";
        var text = $"{char.ToUpperInvariant(reason[0])}{reason[1..]} depois de {state.Attempts} consulta(s).";

        if (polling.OnExpire == PollOnExpire.Expire)
            return StepOutcome.ExpiredPoll(new StepFailure(FailureKind.Permanent, text), report);

        var fields = new JsonObject
        {
            ["duracao_ms"] = (long)(now - (deadline - polling.Deadline)).TotalMilliseconds,
            ["consultas"] = state.Attempts,
            ["sem_resposta"] = true,
            ["conteudo"] = text,
            ["artefatos"] = new JsonObject()
        };
        return StepOutcome.Succeeded(new StepOutput($"Sem resposta: {text}", fields.ToJsonString()), context.BuildDetails()).WithPoll(report);
    }

    // ---------- apoio

    private static RenderContext RenderContext(StepExecutionContext context, JsonNode? initialResponse)
    {
        var request = context.Request;
        return new RenderContext(
            (request.Definition.Variables ?? []).Select(v => v.Name).ToList(),
            request.Variables, request.Item, request.PreviousOutputs, context.LocalNow, new Dictionary<string, string>(), initialResponse);
    }

    /// <summary>O menor entre o timeout da requisição e o tempo máximo da etapa, que aqui vale por passagem (RN-H22).</summary>
    private static TimeSpan Timeout(StepHttp http, StepExecutionContext context)
    {
        var own = TimeSpan.FromSeconds(http.TimeoutSeconds);
        return own < context.Timeout ? own : context.Timeout;
    }

    private static DateTime Earliest(DateTime a, DateTime b) => a <= b ? a : b;

    private static string Summary(HttpResponseSnapshot response, ISecretMasker masker)
    {
        var body = masker.Mask(response.Body).ReplaceLineEndings(" ");
        var text = $"{response.Status}" + (body.Length > 0 ? $": {body}" : string.Empty);
        return text.Length <= StepPollAttempt.SummaryMaxLength ? text : text[..(StepPollAttempt.SummaryMaxLength - 1)] + "…";
    }

    private static string? Truncate(string? text) => text is { Length: > 2000 } ? text[..2000] + "…" : text;

    private static string IdempotencyKey(StepExecutionRequest request)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{request.RunId:N}:{request.Step.Key}:{request.ItemIndex}"));
        return "noctua-" + Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }
}
