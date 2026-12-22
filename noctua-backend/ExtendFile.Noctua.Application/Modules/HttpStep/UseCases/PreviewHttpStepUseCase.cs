using System.Text.Json;
using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Application.Modules.Execution.Pipeline;
using ExtendFile.Noctua.Application.Modules.HttpStep.Requests;
using ExtendFile.Noctua.Application.Modules.HttpStep.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.HttpStep.UseCases;

/// <summary>
/// A prévia "Testar requisição" (RN-H14): monta a requisição com os dados de exemplo e a envia pelo mesmo cliente, com o mesmo guarda
/// de destino e os mesmos limites da etapa. Nada é gravado: não cria execução nem histórico. Fora de GET exige confirmação.
/// </summary>
public class PreviewHttpStepUseCase : IUseCase
{
    public const int MaxShownBodyLength = 20_000;

    private readonly HttpRequestBuilder _builder;
    private readonly IHttpStepClient _client;
    private readonly ISecretMaskerFactory _maskers;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;

    public PreviewHttpStepUseCase(
        HttpRequestBuilder builder, IHttpStepClient client, ISecretMaskerFactory maskers, IClock clock, IInstanceTimeZoneProvider timeZones)
    {
        _builder = builder;
        _client = client;
        _maskers = maskers;
        _clock = clock;
        _timeZones = timeZones;
    }

    public async Task<ErrorOr<HttpStepPreviewResponse>> ExecuteAsync(HttpStepPreviewRequest request, CancellationToken cancellationToken = default)
    {
        var errors = new List<Error>();
        var http = HttpStepRules.Validate(request.Http, "http", errors);
        if (errors.Count > 0)
            return errors;

        if (string.IsNullOrWhiteSpace(http.Url))
            return Error.Validation("http.url", "Informe a URL para testar a requisição.");

        if (http.Method != HttpVerb.Get && !request.Confirmed)
            return Error.Validation("confirmed",
                $"Confirme o envio: {http.Method.ToString().ToUpperInvariant()} para {HostOf(http.Url)} pode ter efeito no serviço de destino.");

        var masker = await _maskers.CreateAsync(cancellationToken);
        var zone = await _timeZones.GetAsync(cancellationToken);
        var outputs = (request.Steps ?? new Dictionary<string, JsonElement>())
            .ToDictionary(s => s.Key, s => new StepOutput(string.Empty, s.Value.GetRawText()));
        var variables = request.Variables ?? new Dictionary<string, string>();
        var render = new RenderContext(
            variables.Keys.ToList(), variables, request.Item, outputs, TimeZoneInfo.ConvertTimeFromUtc(_clock.UtcNow, zone),
            new Dictionary<string, string>());

        var built = await _builder.BuildAsync(http, render, masker, TimeSpan.FromSeconds(http.TimeoutSeconds), idempotencyKey: null, cancellationToken);
        if (built.IsError)
            return new HttpStepPreviewResponse(null, null, new HttpPreviewFailure("Configuration", masker.Mask(string.Join(" ", built.Errors.Select(e => e.Description)))));

        var spec = built.Value;
        var shown = new HttpPreviewRequestView(spec.Method.ToString().ToUpperInvariant(), spec.DisplayUrl, spec.DisplayHeaders, spec.DisplayBody);

        var sent = await _client.SendAsync(spec, cancellationToken);
        if (sent.Failure is { } transport)
        {
            var failure = HttpFailureClassifier.ClassifyError(transport.Error, transport.Message);
            return new HttpStepPreviewResponse(shown, null, new HttpPreviewFailure(failure.Class.ToString(), masker.Mask(failure.Message)));
        }

        var response = sent.Response!;
        var body = masker.Mask(response.Body);
        var truncated = body.Length > MaxShownBodyLength;
        var accepted = HttpFailureClassifier.ClassifyStatus(response.Status, http.AcceptedStatuses, null, _clock.UtcNow) is null;
        var headers = HttpHeaderPolicy.Display(response.Headers).Select(h => h with { Value = masker.Mask(h.Value) }).ToList();

        return new HttpStepPreviewResponse(
            shown, new HttpPreviewResponseView(response.Status, headers, truncated ? body[..MaxShownBodyLength] : body, truncated, response.DurationMs, accepted), null);
    }

    private static string HostOf(string url)
    {
        var scheme = url.IndexOf("://", StringComparison.Ordinal);
        var authority = (scheme < 0 ? url : url[(scheme + 3)..]).Split('/', '?', '#')[0];
        var at = authority.LastIndexOf('@');
        return at >= 0 ? authority[(at + 1)..] : authority;
    }
}
