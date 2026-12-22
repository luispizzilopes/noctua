using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.HttpStep.Responses;

/// <summary>Request e response da prévia, sempre mascarados (RN-H04, RN-H12). Sem <c>Response</c>, <c>Failure</c> diz por quê.</summary>
public record HttpStepPreviewResponse(
    HttpPreviewRequestView? Request, HttpPreviewResponseView? Response, HttpPreviewFailure? Failure);

public record HttpPreviewRequestView(string Method, string Url, IReadOnlyList<HttpPair> Headers, string? Body);

/// <param name="Truncated">O corpo mostrado foi cortado; a prévia mostra até 20 mil caracteres.</param>
public record HttpPreviewResponseView(
    int Status, IReadOnlyList<HttpPair> Headers, string Body, bool Truncated, long DurationMs, bool Accepted);

/// <param name="Kind">Configuration (marcador, segredo, destino), Temporary (rede, timeout) ou Permanent.</param>
public record HttpPreviewFailure(string Kind, string Message);
