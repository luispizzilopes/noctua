using System.Text.Json;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Constants;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

/// <summary>
/// Privilégio mínimo (RN-I07, RN-P04): recusa propostas que liguem o modo "sem restrições", liberem envio de código sem
/// pedido de PR, tragam segredos ou citem caminhos absolutos que a pessoa não informou. Cada recusa vira um erro que volta
/// ao Claude para corrigir.
/// </summary>
public static partial class ProposalGuard
{
    [GeneratedRegex(@"(sk-[A-Za-z0-9_\-]{16,}|gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|AKIA[0-9A-Z]{16}|xox[abprs]-[A-Za-z0-9\-]{10,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|nct_[A-Za-z0-9_\-]{20,})")]
    private static partial Regex KnownSecret();

    [GeneratedRegex(@"(?i)\b(api[_\- ]?key|apikey|token|secret|senha|password)\b\s*[:=]\s*[""']?[A-Za-z0-9_\-./+]{12,}")]
    private static partial Regex AssignedSecret();

    [GeneratedRegex(@"^(git\s+push|gh\s+pr)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BlockedCommand();

    [GeneratedRegex(@"(?<![\w.])(?:/Users/|/home/|/root/|/var/|/etc/|[A-Za-z]:\\)[^\s""'`,;)]*")]
    private static partial Regex AbsolutePath();

    public static IReadOnlyList<string> Check(
        byte[] fileContent, bool opensPullRequests, IReadOnlyCollection<string> informedPaths, AssistantEmailCatalog? emails = null)
    {
        var problems = new List<string>();

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(fileContent);
        }
        catch (JsonException)
        {
            return ["O arquivo da proposta não é um JSON válido."];
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty("automations", out var automations) || automations.ValueKind != JsonValueKind.Array)
                return ["O arquivo precisa da lista \"automations\"."];

            foreach (var automation in automations.EnumerateArray())
            {
                var name = Text(automation, "name") ?? "automação";
                if (!automation.TryGetProperty("definition", out var definition) || definition.ValueKind != JsonValueKind.Object)
                    continue;

                CheckText(Text(definition, "description"), $"a descrição de \"{name}\"", problems, informedPaths);

                if (definition.TryGetProperty("email", out var finalEmail) && finalEmail.ValueKind == JsonValueKind.Object)
                    CheckEmail(finalEmail, $"o e-mail ao terminar de \"{name}\"", emails, problems);

                if (!definition.TryGetProperty("steps", out var steps) || steps.ValueKind != JsonValueKind.Array)
                    continue;

                if (steps.GetArrayLength() > AssistantErrors.MaxSteps)
                    problems.Add($"A automação \"{name}\" tem etapas demais ({steps.GetArrayLength()}); use no máximo {AssistantErrors.MaxSteps}.");

                foreach (var step in steps.EnumerateArray())
                {
                    var stepName = Text(step, "name") ?? Text(step, "key") ?? "etapa";

                    if (string.Equals(Text(step, "actionType"), "Email", StringComparison.OrdinalIgnoreCase))
                    {
                        if (step.TryGetProperty("email", out var stepEmail) && stepEmail.ValueKind == JsonValueKind.Object)
                            CheckEmail(stepEmail, $"a etapa de e-mail \"{stepName}\"", emails, problems);
                        else
                            problems.Add($"A etapa \"{stepName}\" é do tipo Email e precisa do objeto \"email\" (account, recipients).");
                    }

                    if (Flag(step, "unrestricted") || step.TryGetProperty("unrestrictedConfirmation", out var confirmation) && confirmation.ValueKind == JsonValueKind.Object)
                        problems.Add($"A etapa \"{stepName}\" liga o modo \"sem restrições\", que o assistente não pode usar. Refaça com permissões específicas.");

                    if (step.TryGetProperty("permissions", out var permissions) && permissions.ValueKind == JsonValueKind.Object
                        && Flag(permissions, "pushCode") && !opensPullRequests)
                        problems.Add($"A etapa \"{stepName}\" libera envio de código (pushCode), mas a pessoa não pediu para abrir PR. Remova o pushCode ou declare intent.opensPullRequests apenas se ela pediu.");

                    if (step.TryGetProperty("permissions", out var perms) && perms.ValueKind == JsonValueKind.Object
                        && perms.TryGetProperty("allowedCommands", out var commands) && commands.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var command in commands.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!.Trim()))
                        {
                            if (BlockedCommand().IsMatch(command))
                                problems.Add($"A etapa \"{stepName}\" libera o comando \"{command}\", que o Noctua sempre bloqueia (envio e PR são feitos só pelo Noctua). Remova-o e use \"git branch\" ou \"git log\" se precisar olhar o que já foi feito.");
                        }
                    }

                    CheckText(Text(step, "instruction"), $"a instrução da etapa \"{stepName}\"", problems, informedPaths);
                }
            }
        }

        return problems;
    }

    /// <summary>Conta e modelo precisam ser os cadastrados (pelo nome exato); o resto o Noctua valida ao importar.</summary>
    private static void CheckEmail(JsonElement email, string where, AssistantEmailCatalog? catalog, List<string> problems)
    {
        if (catalog is null)
            return;

        var account = Text(email, "account");
        if (string.IsNullOrWhiteSpace(account) || !catalog.Accounts.Contains(account.Trim(), StringComparer.OrdinalIgnoreCase))
            problems.Add($"{where} usa a conta \"{account}\", que não está cadastrada. " + (catalog.Accounts.Count == 0
                ? "Não há nenhuma conta: faça uma pergunta (kind question) pedindo para a pessoa cadastrar uma no menu E-mail e avisar."
                : $"Use exatamente uma destas: {string.Join(", ", catalog.Accounts.Select(a => $"\"{a}\""))}."));

        var template = Text(email, "template");
        if (!string.IsNullOrWhiteSpace(template) && !catalog.Templates.Contains(template.Trim(), StringComparer.OrdinalIgnoreCase))
            problems.Add($"{where} usa o modelo \"{template}\", que não está cadastrado. " + (catalog.Templates.Count == 0
                ? "Não há nenhum modelo: escreva uma mensagem simples (message ou instruction) em vez de template."
                : $"Use exatamente um destes: {string.Join(", ", catalog.Templates.Select(t => $"\"{t}\""))}."));
    }

    private static void CheckText(string? text, string where, List<string> problems, IReadOnlyCollection<string> informedPaths)
    {
        if (string.IsNullOrEmpty(text))
            return;

        if (KnownSecret().IsMatch(text) || AssignedSecret().IsMatch(text))
            problems.Add($"Parece haver um segredo (token, chave ou senha) em {where}. Nunca escreva valores secretos: use {{segredos.NOME}} e avise a pessoa para cadastrá-lo no cofre.");

        foreach (Match match in AbsolutePath().Matches(text))
        {
            var path = match.Value.TrimEnd('.', ':');
            if (!informedPaths.Any(informed => path.StartsWith(informed, StringComparison.OrdinalIgnoreCase)))
                problems.Add($"{Capitalize(where)} cita o caminho \"{path}\", que a pessoa não informou. Use as chaves dos caminhos validados (campo \"workspace\") em vez de caminhos absolutos.");
        }
    }

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string? Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Flag(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
