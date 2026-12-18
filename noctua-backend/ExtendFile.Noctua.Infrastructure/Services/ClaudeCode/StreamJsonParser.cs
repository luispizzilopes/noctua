using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>O que o stream revelou e que importa para classificar uma falha, mesmo sem ser um evento.</summary>
public sealed class StreamEvidence
{
    public bool SawResult { get; internal set; }
    public bool ResultIsError { get; internal set; }
    public string? ResultSubtype { get; internal set; }
    public string? ResultText { get; internal set; }
    public string? TerminalReason { get; internal set; }
    public int? ApiErrorStatus { get; internal set; }

    /// <summary>Campo <c>error</c> da mensagem do assistente (<c>model_not_found</c>, <c>rate_limit</c>, <c>authentication_failed</c>...).</summary>
    public string? AssistantError { get; internal set; }

    /// <summary>Texto da mensagem de erro de API, como o Claude Code a exibiu.</summary>
    public string? ApiErrorText { get; internal set; }

    public string? SessionId { get; internal set; }
    public string? InitModel { get; internal set; }
    public string? AssistantModel { get; internal set; }
    public string? ClaudeVersion { get; internal set; }
}

/// <summary>
/// Converte cada linha do <c>stream-json</c> em eventos tipados. Uma instância por execução: guarda quais
/// chamadas de ferramenta já viu, para dar nome e alvo às negações. Tolerante: o que não reconhece vira
/// <see cref="ClaudeRaw"/>, nunca uma exceção.
/// </summary>
public sealed partial class StreamJsonParser
{
    private const int MaxTargetLength = 2000;

    private static readonly string[] TargetKeys =
        ["file_path", "notebook_path", "command", "url", "query", "pattern", "path"];

    [GeneratedRegex(@"permissions?\s+to\s+use\s+(?<tool>[^\s,.;:]+(?:__[^\s,.;:]+)*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PermissionDeniedText();

    private readonly Dictionary<string, (string Name, string? Target)> _toolUses = new(StringComparer.Ordinal);
    private readonly HashSet<string> _deniedToolUseIds = new(StringComparer.Ordinal);

    public StreamEvidence Evidence { get; } = new();

    public IReadOnlyList<ClaudeEvent> Parse(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return [];

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            return [new ClaudeRaw(line, null, null)];
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return [new ClaudeRaw(line, null, null)];

            var type = GetString(root, "type");
            var subtype = GetString(root, "subtype");

            return type switch
            {
                "system" when subtype == "init" => ParseInit(root, line, type, subtype),
                "assistant" => ParseAssistant(root, line, type, subtype),
                "user" => ParseUser(root, line, type, subtype),
                "result" => ParseResult(root, line, type, subtype),
                "rate_limit_event" => ParseRateLimit(root, line, type, subtype),
                _ => [new ClaudeRaw(line, type, subtype)]
            };
        }
    }

    // O Claude Code informa os limites do plano (sessão de 5 horas e semana) num evento próprio; nada disso exige credencial.
    private static IReadOnlyList<ClaudeEvent> ParseRateLimit(JsonElement root, string line, string? type, string? subtype)
    {
        if (!root.TryGetProperty("rate_limit_info", out var info) || info.ValueKind != JsonValueKind.Object)
            return [new ClaudeRaw(line, type, subtype)];

        var windows = new List<ClaudeUsageWindow>();

        void Add(string? kind, JsonElement element)
        {
            if (kind is not ("five_hour" or "seven_day") || element.ValueKind != JsonValueKind.Object)
                return;
            if (!element.TryGetProperty("utilization", out var utilization) || utilization.ValueKind != JsonValueKind.Number
                || !element.TryGetProperty("resetsAt", out var resetsAt) || resetsAt.ValueKind != JsonValueKind.Number)
                return;

            windows.Add(new ClaudeUsageWindow(
                kind,
                Math.Clamp(utilization.GetDouble(), 0, 1),
                DateTimeOffset.FromUnixTimeSeconds(resetsAt.GetInt64()).UtcDateTime));
        }

        if (info.TryGetProperty("unifiedWindows", out var unified) && unified.ValueKind == JsonValueKind.Object)
        {
            foreach (var window in unified.EnumerateObject())
                Add(window.Name, window.Value);
        }
        else
        {
            Add(GetString(info, "rateLimitType"), info);
        }

        if (windows.Count == 0)
            return [new ClaudeRaw(line, type, subtype)];

        var overage = info.TryGetProperty("isUsingOverage", out var flag) && flag.ValueKind == JsonValueKind.True;
        return [new ClaudeRateLimit(windows, GetString(info, "status"), overage)];
    }

    private IReadOnlyList<ClaudeEvent> ParseInit(JsonElement root, string line, string? type, string? subtype)
    {
        Evidence.SessionId = GetString(root, "session_id") ?? Evidence.SessionId;
        Evidence.InitModel = GetString(root, "model");
        Evidence.ClaudeVersion = GetString(root, "claude_code_version");
        return [new ClaudeRaw(line, type, subtype)];
    }

    private IReadOnlyList<ClaudeEvent> ParseAssistant(JsonElement root, string line, string? type, string? subtype)
    {
        if (!root.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object)
            return [new ClaudeRaw(line, type, subtype)];

        var isApiError = root.TryGetProperty("is_api_error_message", out var flag) && flag.ValueKind == JsonValueKind.True;
        if (GetString(root, "error") is { } assistantError)
            Evidence.AssistantError = assistantError;

        var model = GetString(message, "model");
        if (model is not null && model != "<synthetic>")
            Evidence.AssistantModel = model;

        var events = new List<ClaudeEvent>();
        var apiErrorText = new StringBuilder();

        if (message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
        {
            foreach (var block in content.EnumerateArray())
            {
                var blockType = GetString(block, "type");
                if (blockType == "text" && GetString(block, "text") is { } text && !string.IsNullOrWhiteSpace(text))
                {
                    // A mensagem de erro de API aparece como texto do assistente, mas não é resposta do modelo.
                    if (isApiError)
                        apiErrorText.AppendLine(text);
                    else
                        events.Add(new ClaudeText(text));
                }
                else if (blockType == "tool_use")
                {
                    events.Add(ToToolUse(block));
                }
            }
        }

        if (apiErrorText.Length > 0)
            Evidence.ApiErrorText = apiErrorText.ToString().Trim();

        return events;
    }

    private ClaudeToolUse ToToolUse(JsonElement block)
    {
        var id = GetString(block, "id") ?? string.Empty;
        var name = GetString(block, "name") ?? "(desconhecida)";
        string? target = null;
        var inputJson = "{}";

        if (block.TryGetProperty("input", out var input))
        {
            inputJson = input.GetRawText();
            target = ExtractTarget(input);
        }

        if (id.Length > 0)
            _toolUses[id] = (name, target);

        return new ClaudeToolUse(id, name, target, inputJson);
    }

    private IReadOnlyList<ClaudeEvent> ParseUser(JsonElement root, string line, string? type, string? subtype)
    {
        if (!root.TryGetProperty("message", out var message)
            || !message.TryGetProperty("content", out var content)
            || content.ValueKind != JsonValueKind.Array)
            return [new ClaudeRaw(line, type, subtype)];

        var events = new List<ClaudeEvent>();
        foreach (var block in content.EnumerateArray())
        {
            if (GetString(block, "type") != "tool_result"
                || !block.TryGetProperty("is_error", out var isError) || isError.ValueKind != JsonValueKind.True)
                continue;

            // Negação em tempo real. A lista autoritativa vem no resultado final (permission_denials).
            var match = PermissionDeniedText().Match(ToolResultText(block));
            if (!match.Success)
                continue;

            var toolUseId = GetString(block, "tool_use_id");
            var (name, target) = toolUseId is not null && _toolUses.TryGetValue(toolUseId, out var known)
                ? known
                : (match.Groups["tool"].Value, null);

            if (toolUseId is null || _deniedToolUseIds.Add(toolUseId))
                events.Add(new ClaudeToolDenied(name, target, toolUseId));
        }

        return events.Count > 0 ? events : [new ClaudeRaw(line, type, subtype)];
    }

    private IReadOnlyList<ClaudeEvent> ParseResult(JsonElement root, string line, string? type, string? subtype)
    {
        var isError = root.TryGetProperty("is_error", out var flag) && flag.ValueKind == JsonValueKind.True;
        var text = GetString(root, "result") ?? string.Empty;
        var sessionId = GetString(root, "session_id");

        Evidence.SawResult = true;
        Evidence.ResultIsError = isError;
        Evidence.ResultSubtype = subtype;
        Evidence.ResultText = text;
        Evidence.TerminalReason = GetString(root, "terminal_reason");
        Evidence.SessionId = sessionId ?? Evidence.SessionId;
        if (root.TryGetProperty("api_error_status", out var status) && status.ValueKind == JsonValueKind.Number && status.TryGetInt32(out var code))
            Evidence.ApiErrorStatus = code;

        var events = new List<ClaudeEvent>();

        if (root.TryGetProperty("permission_denials", out var denials) && denials.ValueKind == JsonValueKind.Array)
        {
            foreach (var denial in denials.EnumerateArray())
            {
                var toolUseId = GetString(denial, "tool_use_id");
                if (toolUseId is not null && !_deniedToolUseIds.Add(toolUseId))
                    continue;

                var name = GetString(denial, "tool_name") ?? "(desconhecida)";
                var target = denial.TryGetProperty("tool_input", out var input) ? ExtractTarget(input) : null;
                events.Add(new ClaudeToolDenied(name, target, toolUseId));
            }
        }

        events.Add(ToUsage(root));
        events.Add(new ClaudeResult(text, isError, sessionId));
        return events;
    }

    private ClaudeUsage ToUsage(JsonElement root)
    {
        long input = 0, output = 0, cacheRead = 0, cacheCreation = 0;
        if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
        {
            input = GetLong(usage, "input_tokens");
            output = GetLong(usage, "output_tokens");
            cacheRead = GetLong(usage, "cache_read_input_tokens");
            cacheCreation = GetLong(usage, "cache_creation_input_tokens");
        }

        decimal? cost = null;
        if (root.TryGetProperty("total_cost_usd", out var costElement) && costElement.ValueKind == JsonValueKind.Number)
            cost = costElement.TryGetDecimal(out var exact) ? exact : (decimal)costElement.GetDouble();

        int? turns = root.TryGetProperty("num_turns", out var turnsElement) && turnsElement.TryGetInt32(out var t) ? t : null;

        return new ClaudeUsage(EffectiveModel(root), GetLong(root, "duration_ms"), input, output, cacheRead, cacheCreation, cost, turns);
    }

    /// <summary>
    /// Modelo que de fato respondeu: o da última mensagem real do assistente (o que muda se um reserva assumir); sem
    /// isso, o que mais gastou tokens em <c>modelUsage</c>; por último, o pedido na inicialização. <c>modelUsage</c> vem
    /// depois porque inclui modelos auxiliares das ferramentas (a busca na web usa um modelo menor por dentro) que podem
    /// gastar mais tokens que o principal sem terem respondido.
    /// </summary>
    private string? EffectiveModel(JsonElement root)
    {
        if (Evidence.AssistantModel is { } answered)
            return answered;

        if (root.TryGetProperty("modelUsage", out var perModel) && perModel.ValueKind == JsonValueKind.Object)
        {
            string? best = null;
            long bestTokens = -1;
            foreach (var entry in perModel.EnumerateObject())
            {
                var tokens = entry.Value.ValueKind == JsonValueKind.Object
                    ? GetLong(entry.Value, "inputTokens") + GetLong(entry.Value, "outputTokens")
                    : 0;
                if (tokens > bestTokens)
                {
                    best = entry.Name;
                    bestTokens = tokens;
                }
            }

            if (best is not null)
                return best;
        }

        return Evidence.AssistantModel ?? Evidence.InitModel;
    }

    /// <summary>O argumento que diz "onde" a ferramenta atua: arquivo, comando, endereço, busca...</summary>
    private static string? ExtractTarget(JsonElement input)
    {
        if (input.ValueKind != JsonValueKind.Object)
            return null;

        foreach (var key in TargetKeys)
        {
            if (GetString(input, key) is { Length: > 0 } value)
                return Truncate(value);
        }

        foreach (var property in input.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { Length: > 0 } value)
                return Truncate(value);
        }

        return null;
    }

    private static string ToolResultText(JsonElement block)
    {
        if (!block.TryGetProperty("content", out var content))
            return string.Empty;

        if (content.ValueKind == JsonValueKind.String)
            return content.GetString() ?? string.Empty;

        if (content.ValueKind != JsonValueKind.Array)
            return string.Empty;

        return string.Join('\n', content.EnumerateArray().Select(part => GetString(part, "text") ?? string.Empty));
    }

    private static string Truncate(string value) => value.Length <= MaxTargetLength ? value : value[..MaxTargetLength] + "…";

    private static string? GetString(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(name, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static long GetLong(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(name, out var value)
           && value.ValueKind == JsonValueKind.Number
           && value.TryGetInt64(out var number)
            ? number
            : 0;
}
