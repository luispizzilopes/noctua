using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

/// <summary>
/// Valida os caminhos que a pessoa informou e devolve só fatos (RN-I04): reaproveita a mesma inspeção do cadastro de espaços
/// de trabalho (caminho absoluto, pastas sensíveis antes e depois de resolver links, existência, git). Lê apenas os NOMES
/// dos arquivos da raiz que identificam o projeto; nunca o conteúdo.
/// </summary>
public partial class AssistantPathService
{
    private const int MaxProjectFiles = 12;

    [GeneratedRegex(@"^(package\.json|pnpm-lock\.yaml|yarn\.lock|tsconfig\.json|vite\.config\.[a-z]+|pyproject\.toml|requirements\.txt|go\.mod|Cargo\.toml|pom\.xml|build\.gradle(\.kts)?|Gemfile|composer\.json|Dockerfile|docker-compose\.ya?ml|README(\.md)?|global\.json|Directory\.Build\.props|.+\.(sln|slnx|csproj))$", RegexOptions.IgnoreCase)]
    private static partial Regex ProjectFile();

    private readonly WorkspacePathInspector _inspector;

    public AssistantPathService(WorkspacePathInspector inspector)
    {
        _inspector = inspector;
    }

    public async Task<ErrorOr<PathFactsResponse>> InspectAsync(string key, string path, WorkspaceKind? expects, CancellationToken cancellationToken = default)
    {
        var inspected = await _inspector.InspectAsync(path, cancellationToken);
        if (inspected.IsError)
            return inspected.Errors;

        var kind = inspected.Value.Git.IsRepository ? WorkspaceKind.Repository : WorkspaceKind.Folder;
        if (expects == WorkspaceKind.Repository && kind != WorkspaceKind.Repository)
            return Error.Validation("Assistant.NotARepository", "Essa pasta não é um repositório git. Informe a pasta de um repositório.");

        var canonical = inspected.Value.CanonicalPath;
        var files = new List<string>();
        try
        {
            files.AddRange(Directory.EnumerateFiles(canonical)
                .Select(file => Path.GetFileName(file))
                .Where(name => ProjectFile().IsMatch(name))
                .Order(StringComparer.OrdinalIgnoreCase)
                .Take(MaxProjectFiles));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // sem permissão para listar: os fatos seguem sem a lista de arquivos
        }

        var name = Path.GetFileName(canonical.TrimEnd(Path.DirectorySeparatorChar));
        return new PathFactsResponse(key, canonical, kind, string.IsNullOrWhiteSpace(name) ? canonical : name, inspected.Value.Git.DefaultBranch, files);
    }

    /// <summary>Valida todos os caminhos informados; um inválido não derruba os outros, só vira "não serve" no prompt.</summary>
    public async Task<List<(string Key, PathFactsResponse? Facts, string? Problem)>> InspectAllAsync(
        IReadOnlyList<AssistantPathRequest>? paths, CancellationToken cancellationToken = default)
    {
        var result = new List<(string, PathFactsResponse?, string?)>();
        foreach (var requested in paths ?? [])
        {
            if (string.IsNullOrWhiteSpace(requested.Key) || result.Any(r => string.Equals(r.Item1, requested.Key, StringComparison.OrdinalIgnoreCase)))
                continue;

            var facts = await InspectAsync(requested.Key.Trim(), requested.Path, null, cancellationToken);
            result.Add(facts.IsError
                ? (requested.Key.Trim(), null, facts.FirstError.Description)
                : (requested.Key.Trim(), facts.Value, null));
        }

        return result;
    }
}
