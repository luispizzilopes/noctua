using System.Text.Json;
using ErrorOr;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>
/// Descobre em que pé está o Claude Code da máquina, só para exibir o status e bloquear a ativação de
/// automações. A forma de acesso vem apenas da existência de <c>ANTHROPIC_API_KEY</c>; o "pronto" vem do
/// próprio CLI (<c>auth status</c>), do qual só se lê um booleano. O Noctua não abre nenhum arquivo de
/// credencial e descarta o resto da resposta (e-mail, organização) sem guardar nem expor.
/// </summary>
public sealed partial class ClaudeEnvironmentProbe
{
    public const string InstallHint =
        "O Claude Code não foi encontrado. Instale-o seguindo a documentação oficial da Anthropic e confira se o comando `claude` está no PATH.";

    private const string ApiKeyVariable = "ANTHROPIC_API_KEY";

    [GeneratedRegex(@"\d+\.\d+\.\d+(?:[-+.][0-9A-Za-z.\-]+)?")]
    private static partial Regex VersionPattern();

    private readonly ClaudeCodeSettings _settings;
    private readonly IClock _clock;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private (ClaudeEnvironmentStatus Status, DateTime AtUtc)? _cached;
    private (IReadOnlyList<string> Models, DateTime AtUtc)? _cachedModels;

    public ClaudeEnvironmentProbe(ClaudeCodeSettings settings, IClock clock)
    {
        _settings = settings;
        _clock = clock;
    }

    public async Task<ClaudeEnvironmentStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_cached is { } cached && _clock.UtcNow - cached.AtUtc < _settings.StatusCacheDuration)
                return cached.Status;

            var status = await ProbeAsync(cancellationToken);
            _cached = (status, _clock.UtcNow);
            return status;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Apelidos de modelo da ajuda do CLI instalado (em cache, a ajuda não muda enquanto roda).</summary>
    public async Task<IReadOnlyList<string>> ListModelAliasesAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_cachedModels is { } cached && _clock.UtcNow - cached.AtUtc < TimeSpan.FromMinutes(5))
                return cached.Models;

            var help = await ClaudeProcess.RunToCompletionAsync(
                _settings.BinaryPath, ["--help"], _settings.QuickCommandTimeout, cancellationToken);
            var models = help is { Started: true, ExitCode: 0 } ? ClaudeHelpParser.ParseModelAliases(help.StandardOutput) : [];

            _cachedModels = (models, _clock.UtcNow);
            return models;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>As integrações (MCP) do Claude Code; só leitura. Erro se o CLI não existe ou não respondeu a tempo.</summary>
    public async Task<ErrorOr<IReadOnlyList<McpServerInfo>>> ListMcpServersAsync(CancellationToken cancellationToken = default)
    {
        var result = await ClaudeProcess.RunToCompletionAsync(
            _settings.BinaryPath, ["mcp", "list"], _settings.McpListTimeout, cancellationToken);

        if (!result.Started)
            return Error.Conflict("Claude.Mcp.NotInstalled", InstallHint);
        if (result.TimedOut || result.ExitCode != 0)
            return Error.Conflict("Claude.Mcp.Unavailable", "O Claude Code não respondeu à lista de integrações. Tente de novo em instantes.");

        IReadOnlyList<McpServerInfo> servers = ClaudeMcpListParser.Parse(result.StandardOutput);
        return ErrorOrFactory.From(servers);
    }

    private async Task<ClaudeEnvironmentStatus> ProbeAsync(CancellationToken cancellationToken)
    {
        var accessMode = string.IsNullOrWhiteSpace(_settings.GetEnvironmentVariable(ApiKeyVariable))
            ? ClaudeAccessMode.Account
            : ClaudeAccessMode.ApiKey;

        var version = await ClaudeProcess.RunToCompletionAsync(
            _settings.BinaryPath, ["--version"], _settings.QuickCommandTimeout, cancellationToken);

        if (!version.Started)
            return new ClaudeEnvironmentStatus(false, null, accessMode, false, InstallHint);
        if (version.TimedOut || version.ExitCode != 0)
            return new ClaudeEnvironmentStatus(true, null, accessMode, false,
                "O comando `claude --version` não respondeu como esperado. Confira a instalação do Claude Code.");

        var versionText = ParseVersion(version.StandardOutput);

        // Chave de API presente: o CLI a usa nas execuções; só dá para saber se vale executando de verdade.
        if (accessMode == ClaudeAccessMode.ApiKey)
            return new ClaudeEnvironmentStatus(true, versionText, accessMode, true,
                "Usando a chave de API do ambiente (ANTHROPIC_API_KEY). A validade da chave só é conferida na execução.");

        var loggedIn = await ReadLoggedInAsync(cancellationToken);
        return loggedIn switch
        {
            true => new ClaudeEnvironmentStatus(true, versionText, accessMode, true, null),
            false => new ClaudeEnvironmentStatus(true, versionText, accessMode, false,
                "Você não está logado no Claude Code. Abra um terminal, rode `claude` e entre na sua conta (ou defina ANTHROPIC_API_KEY)."),
            null => new ClaudeEnvironmentStatus(true, versionText, accessMode, true,
                "Não foi possível confirmar o login por esta versão do CLI; se faltar autenticação, a falha aparece na primeira execução.")
        };
    }

    /// <returns><c>true</c>/<c>false</c> conforme o <c>loggedIn</c> do CLI; <c>null</c> se não deu para saber.</returns>
    private async Task<bool?> ReadLoggedInAsync(CancellationToken cancellationToken)
    {
        var result = await ClaudeProcess.RunToCompletionAsync(
            _settings.BinaryPath, ["auth", "status", "--json"], _settings.QuickCommandTimeout, cancellationToken);
        if (!result.Started || result.TimedOut || string.IsNullOrWhiteSpace(result.StandardOutput))
            return null;

        try
        {
            using var document = JsonDocument.Parse(result.StandardOutput);
            // Só este campo é lido; o restante da resposta é descartado aqui.
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("loggedIn", out var loggedIn)
                && loggedIn.ValueKind is JsonValueKind.True or JsonValueKind.False)
                return loggedIn.GetBoolean();
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static string? ParseVersion(string output)
    {
        var match = VersionPattern().Match(output);
        return match.Success ? match.Value : output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
    }
}
