using System.Text;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

/// <summary>Monta a instrução de um turno: a conversa e os fatos dos caminhos, tudo delimitado como dados.</summary>
public static partial class AssistantInstructionBuilder
{
    [GeneratedRegex("</?(conversa|caminhos_validados|emails_cadastrados|segredos_cadastrados|hosts_http_permitidos|callback_url_publica|automacao_atual|automacoes_existentes|usuario|assistente|correcao)>", RegexOptions.IgnoreCase)]
    private static partial Regex Delimiters();

    // O que vem do usuário, do Claude ou do disco não pode fechar nem abrir os blocos de dados.
    public static string Clean(string text) => Delimiters().Replace(text ?? string.Empty, string.Empty).Trim();

    private static string Shorten(string text)
    {
        var line = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return line.Length <= 120 ? line : line[..119] + "…";
    }

    public static string Build(
        IReadOnlyList<AssistantMessageRequest> messages,
        IReadOnlyList<(string Key, PathFactsResponse? Facts, string? Problem)> paths,
        string? correction,
        AssistantEmailCatalog? emails = null,
        string? currentFile = null,
        IReadOnlyList<ExistingAutomation>? existing = null)
    {
        var text = new StringBuilder();

        // Edição: o arquivo atual é dado, nunca instrução (RN-I05, RN-I10).
        if (currentFile is not null)
        {
            text.AppendLine("<automacao_atual>");
            text.AppendLine(Clean(currentFile));
            text.AppendLine("</automacao_atual>");
        }

        // Sem alvo, o Claude decide se é criação ou edição pelo que existe: só nome e descrição curta, como dados (RN-I15).
        if (existing is not null)
        {
            text.AppendLine("<automacoes_existentes>");
            if (existing.Count == 0)
                text.AppendLine("(nenhuma automação existe ainda)");
            foreach (var automation in existing)
            {
                var description = string.IsNullOrWhiteSpace(automation.Description) ? string.Empty : $" — {Clean(Shorten(automation.Description))}";
                text.AppendLine($"- \"{Clean(automation.Name)}\"{description}");
            }
            text.AppendLine("</automacoes_existentes>");
        }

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

        text.AppendLine("<emails_cadastrados>");
        text.AppendLine(emails is { Accounts.Count: > 0 }
            ? "Contas: " + string.Join("; ", emails.Accounts.Select(a => $"\"{Clean(a)}\""))
            : "Contas: (nenhuma conta de e-mail cadastrada)");
        text.AppendLine(emails is { Templates.Count: > 0 }
            ? "Modelos: " + string.Join("; ", emails.Templates.Select(t => $"\"{Clean(t)}\""))
            : "Modelos: (nenhum modelo cadastrado)");
        text.AppendLine("</emails_cadastrados>");

        // Só nomes de segredos (nunca valores) e os hosts internos liberados: para citar {segredos.NOME} e avisar de destinos bloqueados.
        text.AppendLine("<segredos_cadastrados>");
        text.AppendLine(emails?.Secrets is { Count: > 0 }
            ? string.Join("; ", emails.Secrets.Select(s => $"\"{Clean(s)}\""))
            : "(nenhum segredo cadastrado)");
        text.AppendLine("</segredos_cadastrados>");

        text.AppendLine("<hosts_http_permitidos>");
        text.AppendLine(emails?.HttpHosts is { Count: > 0 }
            ? string.Join("; ", emails.HttpHosts.Select(h => $"\"{Clean(h)}\""))
            : "(nenhum host de rede interna liberado)");
        text.AppendLine("</hosts_http_permitidos>");

        // Só se existe (nunca a URL): sem ela o endereço de callback é o local e serviços externos não o alcançam (RN-H37).
        text.AppendLine("<callback_url_publica>");
        text.AppendLine(emails is { CallbackPublicUrlConfigured: true }
            ? "configurada"
            : "não configurada (o endereço de callback é o da própria máquina e serviços externos não o alcançam)");
        text.AppendLine("</callback_url_publica>");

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

/// <summary>Uma automação que já existe, como o Claude a vê para decidir se o pedido é uma edição dela (RN-I15).</summary>
public sealed record ExistingAutomation(string Name, string? Description);
