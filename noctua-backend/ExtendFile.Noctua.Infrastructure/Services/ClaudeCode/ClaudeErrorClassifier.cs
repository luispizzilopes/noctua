using System.Globalization;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <param name="ExitCode">Código de saída do processo, se já terminou.</param>
/// <param name="StandardError">O que o processo escreveu no stderr (limitado).</param>
/// <param name="Stream">O que o parser viu no stdout.</param>
public sealed record FailureEvidence(int? ExitCode, string StandardError, StreamEvidence Stream);

/// <summary>
/// Separa falha temporária (vale esperar e tentar de novo) de falha de configuração (só o usuário resolve) — RN-E06.
/// Regras por sinal, do mais confiável ao menos: campo <c>error</c> do assistente, status HTTP, marcas no stderr
/// e, por último, o texto da mensagem. O que não for reconhecido é temporário, mas com uma única nova tentativa.
/// </summary>
public static partial class ClaudeErrorClassifier
{
    private const int MaxDetailLength = 1000;

    [GeneratedRegex(@"unknown option|unknown command|unknown argument|argument missing|missing required|invalid (?:choice|argument)|too many arguments|error: option", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InvalidArgumentsText();

    [GeneratedRegex(@"not logged in|please run /login|invalid api key|authentication[ _]failed|oauth token (?:has )?expired|invalid x-api-key|unauthorized", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotAuthenticatedText();

    [GeneratedRegex(@"credit balance is too low|insufficient (?:credit|funds)|billing", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsufficientCreditText();

    [GeneratedRegex(@"issue with the selected model|model[_ ]not[_ ]found|unrecognized_model|may not exist or you may not have access", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ModelNotFoundText();

    [GeneratedRegex(@"usage limit|limit reached|hit your (?:usage )?limit|reached your (?:usage )?limit|out of (?:extra )?usage|5-hour limit|weekly limit", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UsageLimitText();

    [GeneratedRegex(@"overloaded|temporarily unavailable|service unavailable|bad gateway|internal server error|api_error|server_error", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ModelUnavailableText();

    [GeneratedRegex(@"unable to connect|econnrefused|econnreset|enotfound|etimedout|eai_again|socket hang up|fetch failed|getaddrinfo|network (?:error|is unreachable)|request timed out|connection (?:error|reset|refused)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NetworkText();

    public static ClaudeFailure Classify(FailureEvidence evidence, DateTime nowUtc, TimeZoneInfo instanceZone)
    {
        var stream = evidence.Stream;
        var stderr = evidence.StandardError ?? string.Empty;

        // Tudo o que o Claude Code disse sobre o problema, na ordem de preferência para o "detalhe".
        var original = FirstNonBlank(stream.ResultText, stream.ApiErrorText, FirstLine(stderr));
        var haystack = string.Join('\n', new[] { stream.ResultText, stream.ApiErrorText, stderr }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var detail = original is null ? null : Truncate(original);

        if (stream.ResultSubtype?.Contains("max_turns", StringComparison.OrdinalIgnoreCase) == true
            || string.Equals(stream.TerminalReason, "max_turns", StringComparison.OrdinalIgnoreCase))
            return Fail(ClaudeFailureKind.MaxTurnsReached,
                "O Claude Code atingiu o limite de turnos da etapa. Aumente o limite de turnos do perfil de modelo.", detail);

        // Sem resultado e com a saída reclamando da linha de comando: argumento inválido.
        if (!stream.SawResult && evidence.ExitCode is not (null or 0) && InvalidArgumentsText().IsMatch(stderr))
            return Fail(ClaudeFailureKind.InvalidArguments,
                "O Claude Code recusou os argumentos da execução. Isso indica um problema de configuração da etapa ou da versão do CLI instalada.", detail);

        if (stream.AssistantError == "model_not_found" || stderr.Contains("[claude-code:unrecognized_model]", StringComparison.Ordinal)
            || (stream.ApiErrorStatus == 404 && ModelNotFoundText().IsMatch(haystack)))
            return Fail(ClaudeFailureKind.ModelNotFound,
                "O modelo informado não existe ou a sua conta não tem acesso a ele. Escolha outro modelo no perfil de modelo.", detail);

        if (stream.AssistantError == "authentication_failed" || stream.ApiErrorStatus is 401 || NotAuthenticatedText().IsMatch(haystack))
            return Fail(ClaudeFailureKind.NotAuthenticated,
                "O Claude Code não está autenticado. Abra um terminal, rode `claude` e entre na sua conta (ou defina ANTHROPIC_API_KEY). O Noctua nunca pede nem guarda as suas credenciais.", detail);

        if (stream.AssistantError == "billing_error" || InsufficientCreditText().IsMatch(haystack))
            return Fail(ClaudeFailureKind.InsufficientCredit,
                "A conta ou a chave de API está sem crédito. Recarregue o saldo e tente de novo.", detail);

        if (UsageLimitText().IsMatch(haystack))
        {
            var hasRelease = UsageLimitReleaseParser.TryParse(haystack, nowUtc, instanceZone, out var release);
            return new ClaudeFailure(
                ClaudeFailureKind.UsageLimit,
                hasRelease
                    ? $"O limite de uso da conta foi atingido e será liberado em {release.ToString("dd/MM 'às' HH:mm", CultureInfo.InvariantCulture)} (UTC). A fila espera a liberação."
                    : "O limite de uso da conta foi atingido. A fila espera a liberação.",
                detail,
                hasRelease ? release : null);
        }

        if (stream.AssistantError == "rate_limit" || stream.ApiErrorStatus is 429)
            return Fail(ClaudeFailureKind.RateLimited,
                "O Claude Code recusou temporariamente por excesso de requisições. Nova tentativa automática.", detail);

        if (stream.ApiErrorStatus is 500 or 502 or 503 or 504 or 529 || stream.AssistantError == "server_error" || ModelUnavailableText().IsMatch(haystack))
            return Fail(ClaudeFailureKind.ModelUnavailable,
                "O modelo está sobrecarregado ou indisponível no momento. Nova tentativa automática (ou troca para o modelo reserva).", detail);

        if (NetworkText().IsMatch(haystack))
            return Fail(ClaudeFailureKind.Network,
                "Falha de rede ao falar com o Claude Code. Nova tentativa automática.", detail);

        return new ClaudeFailure(
            ClaudeFailureKind.Unknown,
            stream.SawResult
                ? "O Claude Code terminou com um erro não reconhecido. Uma nova tentativa será feita uma única vez."
                : "O Claude Code terminou sem devolver resultado. Uma nova tentativa será feita uma única vez.",
            detail,
            MaxRetries: 1);
    }

    public static ClaudeFailure CliNotFound(string binary) => new(
        ClaudeFailureKind.CliNotFound,
        $"O Claude Code não foi encontrado (\"{binary}\"). Instale-o seguindo a documentação oficial da Anthropic e confira se o comando `claude` está no PATH.");

    public static ClaudeFailure InvalidArguments(string description) => new(
        ClaudeFailureKind.InvalidArguments, description);

    public static ClaudeFailure Timeout(TimeSpan limit) => new(
        ClaudeFailureKind.Timeout,
        $"A etapa excedeu o tempo máximo de {FormatDuration(limit)} e foi interrompida.");

    public static ClaudeFailure Cancelled() => new(
        ClaudeFailureKind.Cancelled, "A etapa foi cancelada.");

    private static ClaudeFailure Fail(ClaudeFailureKind kind, string message, string? detail)
        => new(kind, message, detail);

    private static string FormatDuration(TimeSpan duration)
        => duration.TotalMinutes >= 1
            ? $"{(int)duration.TotalMinutes} min"
            : $"{(int)Math.Ceiling(duration.TotalSeconds)} s";

    private static string? FirstNonBlank(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();

    private static string? FirstLine(string text)
        => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => !line.StartsWith("Warning:", StringComparison.Ordinal));

    private static string Truncate(string text) => text.Length <= MaxDetailLength ? text : text[..MaxDetailLength] + "…";
}
