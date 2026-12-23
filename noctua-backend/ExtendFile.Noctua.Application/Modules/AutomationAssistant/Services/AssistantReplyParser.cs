using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

public sealed record ParsedReply(
    string Kind,
    string Message,
    IReadOnlyList<string> Suggestions,
    IReadOnlyList<PathNeedResponse> Needs,
    bool OpensPullRequests,
    byte[]? FileContent,
    string? Target = null);

public sealed record ReplyParseResult(ParsedReply? Reply, string? Problem)
{
    public static ReplyParseResult Ok(ParsedReply reply) => new(reply, null);
    public static ReplyParseResult Fail(string problem) => new(null, problem);
}

/// <summary>Extrai e valida a resposta do Claude (RN-I02). Tolera cerca de código e texto ao redor do JSON.</summary>
public static class AssistantReplyParser
{
    public const string Question = "question";
    public const string Proposal = "proposal";

    public static string? ExtractJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : null;
    }

    public static ReplyParseResult Parse(string? text)
    {
        var json = ExtractJson(text ?? string.Empty);
        if (json is null)
            return ReplyParseResult.Fail("A resposta não é um objeto JSON. Responda só com o objeto JSON pedido.");

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            return ReplyParseResult.Fail($"O JSON da resposta é inválido ({exception.Message}). Corrija e responda só com o objeto JSON.");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return ReplyParseResult.Fail("A resposta precisa ser um objeto JSON.");

            var kind = Read(root, "kind")?.Trim().ToLowerInvariant();
            var message = Read(root, "message")?.Trim();
            if (kind is not (Question or Proposal))
                return ReplyParseResult.Fail("O campo \"kind\" precisa ser \"question\" ou \"proposal\".");
            if (string.IsNullOrWhiteSpace(message))
                return ReplyParseResult.Fail("O campo \"message\" é obrigatório e deve ter o texto para a pessoa.");

            var suggestions = root.TryGetProperty("suggestions", out var s) && s.ValueKind == JsonValueKind.Array
                ? s.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!.Trim())
                    .Where(e => e.Length > 0).Take(6).ToList()
                : [];

            var needs = new List<PathNeedResponse>();
            if (root.TryGetProperty("needs", out var n) && n.ValueKind == JsonValueKind.Array)
            {
                foreach (var need in n.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object))
                {
                    var key = Read(need, "key")?.Trim();
                    var label = Read(need, "label")?.Trim();
                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(label))
                        return ReplyParseResult.Fail("Cada item de \"needs\" precisa de \"key\" e \"label\".");
                    var expects = Enum.TryParse<WorkspaceKind>(Read(need, "expects"), ignoreCase: true, out var parsed) ? parsed : WorkspaceKind.Folder;
                    needs.Add(new PathNeedResponse(key, label, expects));
                }
            }

            // A automação que a pessoa quer editar, pelo nome (RN-I15); vazio ou nulo = criação ou ainda indefinido.
            var target = Read(root, "target")?.Trim();
            if (string.IsNullOrEmpty(target))
                target = null;

            if (kind == Question)
                return ReplyParseResult.Ok(new ParsedReply(Question, message, suggestions, needs, false, null, target));

            if (!root.TryGetProperty("file", out var file) || file.ValueKind != JsonValueKind.Object)
                return ReplyParseResult.Fail("Uma proposta precisa do campo \"file\" com o arquivo de importação.");

            var opens = root.TryGetProperty("intent", out var intent) && intent.ValueKind == JsonValueKind.Object
                && intent.TryGetProperty("opensPullRequests", out var flag) && flag.ValueKind == JsonValueKind.True;

            var bytes = Encoding.UTF8.GetBytes(file.GetRawText());
            return ReplyParseResult.Ok(new ParsedReply(Proposal, message, suggestions, needs, opens, bytes, target));
        }
    }

    private static string? Read(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
