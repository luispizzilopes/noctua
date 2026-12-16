using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <param name="Arguments">Um elemento por argumento, sem shell.</param>
/// <param name="StandardInput">A instrução. Vai por stdin porque já traz segredos resolvidos e um argumento apareceria em <c>ps</c>.</param>
public sealed record ClaudeCommand(IReadOnlyList<string> Arguments, string StandardInput);

/// <summary>
/// Monta os argumentos do <c>claude -p</c>. Valida tudo o que vira argumento: nenhuma string de automação
/// pode virar uma opção do CLI.
/// </summary>
public static partial class ClaudeCommandBuilder
{
    public const int MaxTurnsLimit = 1000;
    public const int MaxToolLength = 500;

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_.\-]{0,99}\z")]
    private static partial Regex McpServerPattern();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_\-]{0,99}\z")]
    private static partial Regex SessionPattern();

    public static bool IsValidModel(string? model) => ClaudeModelName.IsValid(model);

    public static ErrorOr<ClaudeCommand> Build(ClaudeInvocation invocation)
    {
        var errors = new List<Error>();

        if (string.IsNullOrWhiteSpace(invocation.WorkingDirectory) || !Path.IsPathRooted(invocation.WorkingDirectory))
            errors.Add(Invalid("WorkingDirectory", "A pasta de trabalho deve ser um caminho absoluto."));
        if (string.IsNullOrWhiteSpace(invocation.Instruction))
            errors.Add(Invalid("Instruction", "A instrução da etapa não pode ser vazia."));
        if (invocation.Timeout <= TimeSpan.Zero)
            errors.Add(Invalid("Timeout", "O tempo máximo da etapa deve ser maior que zero."));
        if (invocation.Model is not null && !IsValidModel(invocation.Model))
            errors.Add(Invalid("Model", "O identificador do modelo é inválido."));
        if (invocation.Effort is { } effort && !Enum.IsDefined(effort))
            errors.Add(Invalid("Effort", "O nível de esforço é inválido."));
        if (invocation.MaxTurns is { } turns and (< 1 or > MaxTurnsLimit))
            errors.Add(Invalid("MaxTurns", $"O limite de turnos deve estar entre 1 e {MaxTurnsLimit}."));
        if (invocation.ResumeSessionId is not null && !SessionPattern().IsMatch(invocation.ResumeSessionId))
            errors.Add(Invalid("ResumeSessionId", "O identificador da sessão é inválido."));
        if (!Enum.IsDefined(invocation.PermissionMode))
            errors.Add(Invalid("PermissionMode", "O modo de permissão é inválido."));

        foreach (var tool in invocation.AllowedTools.Concat(invocation.DisallowedTools))
        {
            if (!IsValidToolRule(tool))
                errors.Add(Invalid("Tools", $"Regra de ferramenta inválida: \"{Truncate(tool)}\"."));
        }

        foreach (var server in invocation.AllowedMcpServers)
        {
            if (!McpServerPattern().IsMatch(server))
                errors.Add(Invalid("AllowedMcpServers", $"Nome de integração inválido: \"{Truncate(server)}\"."));
        }

        if (errors.Count > 0)
            return errors;

        var args = new List<string> { "-p", "--output-format", "stream-json", "--verbose" };

        if (invocation.ResumeSessionId is not null)
            args.AddRange(["--resume", invocation.ResumeSessionId]);
        if (invocation.Model is not null)
            args.AddRange(["--model", invocation.Model]);
        if (invocation.Effort is { } level)
            args.AddRange(["--effort", EffortName(level)]);
        if (invocation.MaxTurns is { } maxTurns)
            args.AddRange(["--max-turns", maxTurns.ToString(System.Globalization.CultureInfo.InvariantCulture)]);

        // Integração (MCP) liberada vira regra "mcp__<servidor>" (todas as ferramentas do servidor).
        var allowed = invocation.AllowedTools
            .Concat(invocation.AllowedMcpServers.Select(server => $"mcp__{server}"))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (allowed.Count > 0)
        {
            args.Add("--allowedTools");
            args.AddRange(allowed);
        }

        var disallowed = invocation.DisallowedTools.Distinct(StringComparer.Ordinal).ToList();
        if (disallowed.Count > 0)
        {
            args.Add("--disallowedTools");
            args.AddRange(disallowed);
        }

        if (invocation.PermissionMode == ClaudePermissionMode.AcceptEdits)
            args.AddRange(["--permission-mode", "acceptEdits"]);

        // Forma "--opção=valor": o texto livre nunca é confundido com outra opção.
        if (!string.IsNullOrWhiteSpace(invocation.AppendSystemPrompt))
            args.Add($"--append-system-prompt={invocation.AppendSystemPrompt}");

        // Nenhuma integração liberada: não carrega nenhum servidor MCP (config vazia + modo estrito).
        // Com integrações liberadas não dá para ser estrito: as definições dos servidores ficam na
        // configuração do próprio Claude Code, que o Noctua não lê. A permissão por regra faz o resto.
        if (!invocation.Unrestricted && invocation.AllowedMcpServers.Count == 0)
            args.AddRange(["--mcp-config", "{\"mcpServers\":{}}", "--strict-mcp-config"]);

        if (invocation.Unrestricted)
            args.Add("--dangerously-skip-permissions");

        return new ClaudeCommand(args, invocation.Instruction);
    }

    private static bool IsValidToolRule(string? tool)
        => !string.IsNullOrWhiteSpace(tool)
           && tool.Length <= MaxToolLength
           && tool[0] != '-'
           && !tool.Any(char.IsControl);

    private static string EffortName(ClaudeEffort effort) => effort switch
    {
        ClaudeEffort.Low => "low",
        ClaudeEffort.Medium => "medium",
        ClaudeEffort.High => "high",
        ClaudeEffort.XHigh => "xhigh",
        ClaudeEffort.Max => "max",
        _ => throw new ArgumentOutOfRangeException(nameof(effort))
    };

    private static Error Invalid(string field, string description)
        => Error.Validation($"Claude.Invocation.{field}", description);

    private static string Truncate(string value) => value.Length <= 60 ? value : value[..60] + "…";
}
