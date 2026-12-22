using System.Text.Json;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Constants;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;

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

                    CheckHttp(step, stepName, emails, problems, informedPaths);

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
                    CheckCallbackMarkerScope(step, stepName, problems);
                }
            }
        }

        return problems;
    }

    /// <summary>
    /// Etapa HTTP: precisa do objeto "http"; etapa de polling, do objeto "polling" (consulta e ao menos uma condição de sucesso).
    /// Todo segredo citado precisa estar no cofre (pelo nome exato) e credenciais nunca vão escritas na URL, nos headers
    /// sensíveis, na query nem no body (RN-H04, RN-P10). A estrutura da requisição o Noctua valida ao importar.
    /// </summary>
    private static void CheckHttp(JsonElement step, string stepName, AssistantEmailCatalog? catalog, List<string> problems, IReadOnlyCollection<string> informedPaths)
    {
        var actionType = Text(step, "actionType");
        var isHttp = string.Equals(actionType, "Http", StringComparison.OrdinalIgnoreCase);
        var isPolling = string.Equals(actionType, "HttpPolling", StringComparison.OrdinalIgnoreCase);
        var isCallback = string.Equals(actionType, "HttpCallback", StringComparison.OrdinalIgnoreCase);
        var hasHttp = step.TryGetProperty("http", out var http) && http.ValueKind == JsonValueKind.Object;
        var hasPolling = step.TryGetProperty("polling", out var polling) && polling.ValueKind == JsonValueKind.Object;
        var hasCallback = step.TryGetProperty("callback", out var callback) && callback.ValueKind == JsonValueKind.Object;

        if (hasHttp && !isHttp)
            problems.Add($"A etapa \"{stepName}\" tem o objeto \"http\" mas não é do tipo Http. Use \"actionType\": \"Http\".");
        if (hasPolling && !isPolling)
            problems.Add($"A etapa \"{stepName}\" tem o objeto \"polling\" mas não é do tipo HttpPolling. Use \"actionType\": \"HttpPolling\".");

        if (hasCallback && !isCallback)
            problems.Add($"A etapa \"{stepName}\" tem o objeto \"callback\" mas não é do tipo HttpCallback. Use \"actionType\": \"HttpCallback\".");

        if (isPolling)
        {
            CheckPolling(stepName, step, hasPolling, polling, hasHttp, catalog, problems, informedPaths);
            return;
        }

        if (isCallback)
        {
            CheckCallback(stepName, step, hasCallback, callback, hasHttp, hasPolling, catalog, problems, informedPaths);
            return;
        }

        if (!isHttp)
            return;

        if (!hasHttp)
        {
            problems.Add($"A etapa \"{stepName}\" é do tipo Http e precisa do objeto \"http\" (method, url, headers, query, body).");
            return;
        }

        CheckRequest(http, $"a requisição da etapa \"{stepName}\"", catalog, problems, informedPaths);
    }

    /// <summary>
    /// Etapa de polling: "polling.poll" é obrigatória e "polling.initial" opcional, ambas conferidas como uma requisição HTTP.
    /// Sem ao menos uma condição de sucesso a etapa não ativa (RN-H19), e sem requisição inicial {requisicao.*} não existe (RN-H17).
    /// </summary>
    private static void CheckPolling(
        string stepName, JsonElement step, bool hasPolling, JsonElement polling, bool hasHttp, AssistantEmailCatalog? catalog, List<string> problems, IReadOnlyCollection<string> informedPaths)
    {
        if (hasHttp)
            problems.Add($"A etapa \"{stepName}\" é do tipo HttpPolling: as requisições vão dentro de \"polling\" (initial e poll), não em \"http\".");

        if (!hasPolling)
        {
            problems.Add($"A etapa \"{stepName}\" é do tipo HttpPolling e precisa do objeto \"polling\" (poll, success, failure, intervalSeconds, deadlineMinutes).");
            return;
        }

        var hasInitial = polling.TryGetProperty("initial", out var initial) && initial.ValueKind == JsonValueKind.Object;
        if (hasInitial)
            CheckRequest(initial, $"a requisição inicial da etapa \"{stepName}\"", catalog, problems, informedPaths);

        if (!polling.TryGetProperty("poll", out var poll) || poll.ValueKind != JsonValueKind.Object)
            problems.Add($"A etapa \"{stepName}\" precisa de \"polling.poll\", a requisição repetida a cada consulta (method, url, headers, query).");
        else
        {
            CheckRequest(poll, $"a consulta da etapa \"{stepName}\"", catalog, problems, informedPaths);

            if (!hasInitial && ContainsRequestMarker(poll))
                problems.Add($"A consulta da etapa \"{stepName}\" usa {{requisicao.*}}, mas a etapa não tem requisição inicial (\"polling.initial\"). Inclua a inicial ou tire o marcador.");
        }

        if (hasInitial && ContainsRequestMarker(initial))
            problems.Add($"A requisição inicial da etapa \"{stepName}\" usa {{requisicao.*}}, que só vale na consulta.");

        if (!polling.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.Array || success.GetArrayLength() == 0)
            problems.Add($"A etapa \"{stepName}\" precisa de ao menos uma condição de sucesso em \"polling.success\" (kind Field sobre status ou corpo.campo); sem ela o polling não sabe quando terminar.");

        foreach (var list in new[] { "success", "failure" })
        {
            if (!polling.TryGetProperty(list, out var conditions) || conditions.ValueKind != JsonValueKind.Array)
                continue;

            CheckConditionPaths(conditions, DeclaredFields(step), stepName, $"polling.{list}", problems);

            foreach (var condition in conditions.EnumerateArray())
            {
                if (!string.Equals(Text(condition, "kind"), "Field", StringComparison.OrdinalIgnoreCase))
                    problems.Add($"A etapa \"{stepName}\" tem em \"polling.{list}\" uma condição que não é do tipo Field. O polling só avalia status, cabecalhos.nome e corpo.campo, sem pergunta em linguagem natural.");
            }
        }
    }

    /// <summary>
    /// Etapa de callback: precisa de "callback.request" (conferida como uma requisição HTTP), sem {requisicao.*}; o segredo do remetente
    /// tem de existir no cofre pelo nome exato, as condições de falha são só de campo e o prazo respeita o máximo de 30 dias (RN-H29 a RN-H35).
    /// Não recusa a requisição sem {callback.url}: a pessoa pode já ter o callback configurado no serviço (RN-H30).
    /// </summary>
    private static void CheckCallback(
        string stepName, JsonElement step, bool hasCallback, JsonElement callback, bool hasHttp, bool hasPolling, AssistantEmailCatalog? catalog,
        List<string> problems, IReadOnlyCollection<string> informedPaths)
    {
        var declaredFields = DeclaredFields(step);
        if (hasHttp || hasPolling)
            problems.Add($"A etapa \"{stepName}\" é do tipo HttpCallback: a requisição vai dentro de \"callback.request\", não em \"http\" nem em \"polling\".");

        if (!hasCallback)
        {
            problems.Add($"A etapa \"{stepName}\" é do tipo HttpCallback e precisa do objeto \"callback\" (request, deadlineMinutes, onExpire, sender, failure).");
            return;
        }

        if (!callback.TryGetProperty("request", out var request) || request.ValueKind != JsonValueKind.Object)
            problems.Add($"A etapa \"{stepName}\" precisa de \"callback.request\", a requisição que dispara o trabalho (method, url, headers, query, body).");
        else
        {
            CheckRequest(request, $"a requisição da etapa \"{stepName}\"", catalog, problems, informedPaths);

            if (ContainsRequestMarker(request))
                problems.Add($"A requisição da etapa \"{stepName}\" usa {{requisicao.*}}, que só existe na consulta de uma etapa de polling.");
        }

        if (callback.TryGetProperty("deadlineMinutes", out var deadline) && deadline.ValueKind == JsonValueKind.Number
            && (!deadline.TryGetInt32(out var minutes) || minutes < 1 || minutes > 30 * 24 * 60))
            problems.Add($"O prazo do callback da etapa \"{stepName}\" deve ficar entre 1 minuto e 30 dias (43200 minutos).");

        if (callback.TryGetProperty("sender", out var sender) && sender.ValueKind == JsonValueKind.Object)
        {
            var secret = Text(sender, "secretName");
            var known = catalog?.Secrets;
            if (string.IsNullOrWhiteSpace(secret))
                problems.Add($"A validação do remetente da etapa \"{stepName}\" precisa de \"secretName\", o NOME de um segredo do cofre (nunca o valor).");
            else if (known is null || !known.Contains(secret, StringComparer.Ordinal))
                problems.Add($"A validação do remetente da etapa \"{stepName}\" usa o segredo \"{secret}\", que não está cadastrado. " + (known is null or { Count: 0 }
                    ? "Não há nenhum segredo: faça uma pergunta (kind question) pedindo para a pessoa cadastrá-lo no menu Segredos e avisar."
                    : $"Use exatamente um destes: {string.Join(", ", known.Select(k => $"\"{k}\""))}, ou peça que a pessoa cadastre o que falta."));

            CheckText(secret, $"o segredo do remetente da etapa \"{stepName}\"", problems, informedPaths);
        }

        if (callback.TryGetProperty("failure", out var failure) && failure.ValueKind == JsonValueKind.Array)
        {
            foreach (var condition in failure.EnumerateArray())
            {
                if (!string.Equals(Text(condition, "kind"), "Field", StringComparison.OrdinalIgnoreCase))
                    problems.Add($"A etapa \"{stepName}\" tem em \"callback.failure\" uma condição que não é do tipo Field. A condição de falha só avalia corpo.campo, cabecalhos.nome e query.nome, sem pergunta em linguagem natural.");
            }

            CheckConditionPaths(failure, declaredFields, stepName, "callback.failure", problems);
        }
    }

    /// <summary>Os nomes dos campos de retorno declarados na etapa (lista vazia = nenhum declarado).</summary>
    private static IReadOnlyList<string> DeclaredFields(JsonElement step)
        => step.TryGetProperty("returnFields", out var fields) && fields.ValueKind == JsonValueKind.Array
            ? fields.EnumerateArray().Select(f => Text(f, "name")).OfType<string>().ToList()
            : [];

    /// <summary>
    /// Com campos de retorno declarados, uma condição sobre <c>corpo.x</c> só vale se <c>x</c> for um deles: um caminho mal escrito
    /// deixaria a condição sempre falsa, e o Noctua recusa ao salvar (RN-H19, RN-H34). Aqui o erro volta ao Claude para corrigir.
    /// </summary>
    private static void CheckConditionPaths(JsonElement conditions, IReadOnlyList<string> declared, string stepName, string list, List<string> problems)
    {
        if (declared.Count == 0)
            return;

        foreach (var condition in conditions.EnumerateArray())
        {
            var field = Text(condition, "field");
            if (field is null || !field.StartsWith("corpo.", StringComparison.Ordinal))
                continue;

            var name = field.Split('.')[1];
            if (!declared.Contains(name, StringComparer.Ordinal))
                problems.Add($"A condição \"{field}\" de \"{list}\" da etapa \"{stepName}\" lê um campo que não está em returnFields ({string.Join(", ", declared)}). Declare \"{name}\" em returnFields ou corrija o caminho.");
        }
    }

    private static bool ContainsRequestMarker(JsonElement request)
        => request.GetRawText().Contains("{requisicao.", StringComparison.Ordinal);

    /// <summary>Confere uma requisição (URL, headers, query e body): URL presente, segredos cadastrados e nenhuma credencial escrita.</summary>
    private static void CheckRequest(JsonElement http, string where, AssistantEmailCatalog? catalog, List<string> problems, IReadOnlyCollection<string> informedPaths)
    {
        if (string.IsNullOrWhiteSpace(Text(http, "url")))
            problems.Add($"{Capitalize(where)} está sem URL. Peça a URL à pessoa em vez de inventá-la.");

        // Cada texto que o Noctua resolve na hora do envio, com a marca de "valor sensível" (header ou parâmetro de nome sensível).
        var texts = new List<(string Text, bool Sensitive, string Label)> { (Text(http, "url") ?? string.Empty, false, "a URL") };
        foreach (var (list, noun) in new[] { ("headers", "o header"), ("query", "o parâmetro"), ("form", "o campo") })
        {
            var source = list == "form" ? (http.TryGetProperty("body", out var body) && body.ValueKind == JsonValueKind.Object ? body : default) : http;
            if (source.ValueKind != JsonValueKind.Object || !source.TryGetProperty(list, out var pairs) || pairs.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var pair in pairs.EnumerateArray())
            {
                var name = Text(pair, "name") ?? string.Empty;
                texts.Add((name, false, $"o nome {noun} \"{name}\""));
                texts.Add((Text(pair, "value") ?? string.Empty, HttpHeaderPolicy.IsSensitive(name), $"{noun} \"{name}\""));
            }
        }

        if (http.TryGetProperty("body", out var bodyElement) && bodyElement.ValueKind == JsonValueKind.Object)
            texts.Add((Text(bodyElement, "text") ?? string.Empty, false, "o body"));

        var known = catalog?.Secrets;
        foreach (var (text, sensitive, label) in texts)
        {
            CheckText(text, $"{label}, em {where},", problems, informedPaths);

            if (sensitive && text.Length > 0 && !text.Contains("{segredos.", StringComparison.Ordinal))
                problems.Add($"{Capitalize(label)}, em {where}, leva uma credencial escrita no valor. Use {{segredos.NOME}} (um segredo de <segredos_cadastrados>) em vez do valor.");

            foreach (var secret in SecretReferences.Extract(text))
            {
                if (known is null || known.Contains(secret, StringComparer.Ordinal))
                    continue;

                problems.Add($"{Capitalize(where)} usa o segredo \"{secret}\", que não está cadastrado. " + (known.Count == 0
                    ? "Não há nenhum segredo: faça uma pergunta (kind question) pedindo para a pessoa cadastrá-lo no menu Segredos e avisar."
                    : $"Use exatamente um destes: {string.Join(", ", known.Select(k => $"\"{k}\""))}, ou peça que a pessoa cadastre o que falta."));
            }
        }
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

    /// <summary>{callback.url} e {callback.token} só existem na requisição da própria etapa de callback (RN-H30): em qualquer outra etapa ou na instrução, a Noctua recusa ao salvar.</summary>
    private static void CheckCallbackMarkerScope(JsonElement step, string stepName, List<string> problems)
    {
        const string marker = "{callback.";
        var isCallback = string.Equals(Text(step, "actionType"), "HttpCallback", StringComparison.OrdinalIgnoreCase);

        // Na etapa de callback só a requisição pode usar os marcadores; em qualquer outra, nada da etapa pode.
        var misplaced = isCallback
            ? (Text(step, "instruction") ?? string.Empty).Contains(marker, StringComparison.Ordinal)
              || (step.TryGetProperty("returnFields", out var fields) && fields.GetRawText().Contains(marker, StringComparison.Ordinal))
            : step.GetRawText().Contains(marker, StringComparison.Ordinal);

        if (misplaced)
            problems.Add($"A etapa \"{stepName}\" usa {{callback.…}} fora da requisição de uma etapa HttpCallback. Esses marcadores só existem em \"callback.request\".");
    }

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string? Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool Flag(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
