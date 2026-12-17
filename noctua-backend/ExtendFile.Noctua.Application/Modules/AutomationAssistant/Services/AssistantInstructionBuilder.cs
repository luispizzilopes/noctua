using System.Text;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

/// <summary>Monta a instrução de um turno: a conversa e os fatos dos caminhos, tudo delimitado como dados.</summary>
public static partial class AssistantInstructionBuilder
{
    [GeneratedRegex("</?(conversa|caminhos_validados|usuario|assistente|correcao)>", RegexOptions.IgnoreCase)]
    private static partial Regex Delimiters();

    // O que vem do usuário, do Claude ou do disco não pode fechar nem abrir os blocos de dados.
    public static string Clean(string text) => Delimiters().Replace(text ?? string.Empty, string.Empty).Trim();

    public static string Build(
        IReadOnlyList<AssistantMessageRequest> messages,
        IReadOnlyList<(string Key, PathFactsResponse? Facts, string? Problem)> paths,
        string? correction)
    {
        var text = new StringBuilder();

        text.AppendLine("<conversa>");
        foreach (var message in messages)
        {
            var tag = message.Role == AssistantRole.User ? "usuario" : "assistente";
            text.AppendLine($"<{tag}>{Clean(message.Content)}</{tag}>");
        }
        text.AppendLine("</conversa>");

        text.AppendLine("<caminhos_validados>");
        if (paths.Count == 0)
            text.AppendLine("(nenhum caminho informado ainda)");
        foreach (var (key, facts, problem) in paths)
        {
            if (facts is null)
            {
                text.AppendLine($"- {Clean(key)}: NÃO SERVE, {Clean(problem ?? "caminho inválido")}. Peça outro caminho com \"needs\".");
                continue;
            }

            var files = facts.ProjectFiles.Count == 0 ? "nenhum arquivo de projeto reconhecido" : string.Join(", ", facts.ProjectFiles.Select(Clean));
            var branch = facts.DefaultBranch is null ? "sem branch" : $"branch padrão {Clean(facts.DefaultBranch)}";
            var kind = facts.Kind == Domain.Modules.Workspace.Enums.WorkspaceKind.Repository ? "repositório git" : "pasta (não é repositório git)";
            text.AppendLine($"- {Clean(key)}: {kind}, nome \"{Clean(facts.Name)}\", {branch}, arquivos: {files}");
        }
        text.AppendLine("</caminhos_validados>");

        if (!string.IsNullOrWhiteSpace(correction))
        {
            text.AppendLine("<correcao>");
            text.AppendLine(Clean(correction));
            text.AppendLine("</correcao>");
        }

        text.AppendLine();
        text.Append("Responda agora com UM objeto JSON (question ou proposal), sem nenhum texto fora dele.");
        return text.ToString();
    }
}
