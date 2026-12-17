using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>A etapa de e-mail e o e-mail do fim da execução viajando por exportação/importação e pelo assistente de criação.</summary>
public class EmailPortabilityAndAssistantTests : IAsyncLifetime
{
    private const string Password = "senha-que-nunca-viaja-3Kx";

    private RunEngineKit _kit = null!;
    private HttpClient Client => _kit.Client;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        await _kit.SetLimitsAsync();
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private async Task<Guid> AccountAsync(HttpClient? client = null, string name = "Principal")
        => (await ReadAsync(await (client ?? Client).PostAsJsonAsync("/api/v1/email-accounts", new
        {
            name, host = "smtp.exemplo.com", port = 587, security = "StartTls", username = "robo@exemplo.com",
            password = Password, fromAddress = "robo@exemplo.com", fromName = "Noctua"
        }))).GetProperty("id").GetGuid();

    private async Task<Guid> TemplateAsync(HttpClient? client = null, string name = "Aviso")
        => (await ReadAsync(await (client ?? Client).PostAsJsonAsync("/api/v1/email-templates",
            new { name, subject = "Aviso de {automacao}", body = "<p>{execucao.resumo}</p>", format = "Html" }))).GetProperty("id").GetGuid();

    private async Task<Guid> OriginAsync(Guid account, Guid template)
    {
        var step = Step("avisar", instruction: "Resultado de {etapas.coleta}.", type: "Email");
        step["email"] = new { accountId = account, recipients = new[] { "ana@exemplo.com" }, templateId = (Guid?)null, subject = "Meio do caminho" };
        var coleta = Step("coleta", to: "avisar");

        var id = await _kit.CreateAutomationAsync("Origem", steps: [coleta, step], activate: false);
        var saved = await Client.PutAsJsonAsync($"/api/v1/automations/{id}/email", new
        {
            enabled = true, accountId = account, recipients = new[] { "bia@exemplo.com", "caio@exemplo.com" }, sendOn = "OnFailure",
            subject = (string?)null, templateId = template, message = (string?)null
        });
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        return id;
    }

    private static object[] CopyDecision(string name, string newName) => [new { kind = "Automation", name, action = "Copy", newName }];

    // ---------- exportar e importar

    [Fact]
    public async Task Export_carries_the_email_step_and_the_final_email_by_name_and_never_the_password()
    {
        var automation = await OriginAsync(await AccountAsync(), await TemplateAsync());

        var response = await ExportAsync(Client, new { automationIds = new[] { automation } });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);

        Assert.DoesNotContain(Password, text);
        using var json = JsonDocument.Parse(text);
        var definition = json.RootElement.GetProperty("automations")[0].GetProperty("definition");
        var step = definition.GetProperty("steps").EnumerateArray().Single(s => s.GetProperty("key").GetString() == "avisar");
        Assert.Equal("Principal", step.GetProperty("email").GetProperty("account").GetString());
        Assert.Equal("Meio do caminho", step.GetProperty("email").GetProperty("subject").GetString());
        var final = definition.GetProperty("email");
        Assert.Equal("Principal", final.GetProperty("account").GetString());
        Assert.Equal("Aviso", final.GetProperty("template").GetString());
        Assert.Equal("OnFailure", final.GetProperty("sendOn").GetString());
        Assert.Equal(2, final.GetProperty("recipients").GetArrayLength());
    }

    [Fact]
    public async Task Importing_a_copy_in_the_same_instance_reconnects_account_template_and_recipients()
    {
        var account = await AccountAsync();
        var template = await TemplateAsync();
        var automation = await OriginAsync(account, template);
        var file = await (await ExportAsync(Client, new { automationIds = new[] { automation } })).Content.ReadAsByteArrayAsync();

        var imported = await ReadAsync(await ConfirmAsync(Client, file, decisions: CopyDecision("Origem", "Origem copiada")));

        var copyId = imported.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid();
        var copy = await _kit.GetAutomationAsync(copyId);
        var step = copy.GetProperty("definition").GetProperty("steps").EnumerateArray().Single(s => s.GetProperty("key").GetString() == "avisar");
        Assert.Equal(account, step.GetProperty("email").GetProperty("accountId").GetGuid());
        Assert.Equal("Meio do caminho", step.GetProperty("email").GetProperty("subject").GetString());

        var rule = await ReadAsync(await Client.GetAsync($"/api/v1/automations/{copyId}/email"));
        Assert.Equal(account, rule.GetProperty("accountId").GetGuid());
        Assert.Equal(template, rule.GetProperty("templateId").GetGuid());
        Assert.Equal("OnFailure", rule.GetProperty("sendOn").GetString());
        Assert.Equal(["bia@exemplo.com", "caio@exemplo.com"], rule.GetProperty("recipients").EnumerateArray().Select(r => r.GetString()));

        // A original continua com a dela.
        Assert.True((await Client.GetAsync($"/api/v1/automations/{automation}/email")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Importing_where_the_account_does_not_exist_warns_leaves_the_step_blank_and_skips_the_final_email()
    {
        var automation = await OriginAsync(await AccountAsync(), await TemplateAsync());
        var file = await (await ExportAsync(Client, new { automationIds = new[] { automation } })).Content.ReadAsByteArrayAsync();

        using var other = await CreateAsync();
        await other.SetLimitsAsync();
        var analysis = await ReadAsync(await AnalyzeAsync(other.Client, file));
        var warnings = string.Join(" | ", analysis.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()));
        Assert.Contains("conta de e-mail \"Principal\"", warnings);

        var imported = await ReadAsync(await ConfirmAsync(other.Client, file));
        var id = imported.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid();

        var step = (await other.GetAutomationAsync(id)).GetProperty("definition").GetProperty("steps").EnumerateArray()
            .Single(s => s.GetProperty("key").GetString() == "avisar");
        Assert.Equal(Guid.Empty, step.GetProperty("email").GetProperty("accountId").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"/api/v1/automations/{id}/email")).StatusCode);

        // Sem conta a etapa bloqueia a ativação, com o motivo.
        var activate = await other.Client.PostAsync($"/api/v1/automations/{id}/activate", null);
        Assert.Equal(HttpStatusCode.BadRequest, activate.StatusCode);
    }

    // ---------- assistente

    private static string Proposal(string account = "Principal", string? stepTemplate = null, string? finalTemplate = null) => JsonSerializer.Serialize(new
    {
        formatVersion = 1,
        noctuaVersion = "1.0.0",
        automations = new[]
        {
            new
            {
                name = "Resumo por e-mail",
                definition = new
                {
                    destination = new { kind = "Board", name = "Resumos" },
                    steps = new object[]
                    {
                        new { key = "coleta", name = "Coleta", actionType = "Free", instruction = "Colete as novidades.", links = new[] { new { to = "avisar" } } },
                        new
                        {
                            key = "avisar", name = "Avisar", actionType = "Email",
                            instruction = stepTemplate is null ? "Novidades: {etapas.coleta}" : "",
                            email = new { account, recipients = new[] { "ana@exemplo.com" }, template = stepTemplate }
                        }
                    },
                    triggers = new[] { new { schedule = new { type = "Manual" } } },
                    email = new
                    {
                        enabled = true, account, recipients = new[] { "bia@exemplo.com" }, sendOn = "Always",
                        template = finalTemplate, message = finalTemplate is null ? "Terminou: {execucao.estado}" : null
                    }
                },
                pendencies = Array.Empty<object>()
            }
        },
        boards = new[] { new { name = "Resumos", columns = new[] { "Para revisar" } } }
    });

    private async Task<HttpResponseMessage> CreateFromAssistantAsync(string file)
        => await Client.PostAsJsonAsync("/api/v1/automation-assistant/create", new
        {
            fileContent = file,
            analysisHash = HashOf(Encoding.UTF8.GetBytes(file)),
            paths = Array.Empty<object>(),
            opensPullRequests = false
        });

    [Fact]
    public async Task The_assistant_can_create_an_email_step_and_the_final_email_with_registered_names()
    {
        var account = await AccountAsync();
        var template = await TemplateAsync();

        var created = await ReadAsync(await CreateFromAssistantAsync(Proposal(finalTemplate: "Aviso")));

        var id = created.GetProperty("id").GetGuid();
        var step = created.GetProperty("definition").GetProperty("steps").EnumerateArray().Single(s => s.GetProperty("key").GetString() == "avisar");
        Assert.Equal("Email", step.GetProperty("actionType").GetString());
        Assert.Equal(account, step.GetProperty("email").GetProperty("accountId").GetGuid());
        Assert.Equal(["ana@exemplo.com"], step.GetProperty("email").GetProperty("recipients").EnumerateArray().Select(r => r.GetString()));

        var rule = await ReadAsync(await Client.GetAsync($"/api/v1/automations/{id}/email"));
        Assert.Equal(account, rule.GetProperty("accountId").GetGuid());
        Assert.Equal(template, rule.GetProperty("templateId").GetGuid());
        Assert.Equal("Draft", created.GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_assistant_refuses_an_account_or_template_that_is_not_registered_and_lists_the_real_ones()
    {
        await AccountAsync();

        var unknownAccount = await CreateFromAssistantAsync(Proposal(account: "Conta inventada"));
        await unknownAccount.AssertProblemOrValidationAsync("Conta inventada", "\"Principal\"");

        var unknownTemplate = await CreateFromAssistantAsync(Proposal(finalTemplate: "Modelo inventado"));
        await unknownTemplate.AssertProblemOrValidationAsync("Modelo inventado", "não há nenhum modelo", ignoreCase: true);
    }

    [Fact]
    public async Task The_assistant_with_no_account_registered_is_told_to_ask_the_person_to_register_one()
    {
        var response = await CreateFromAssistantAsync(Proposal());

        await response.AssertProblemOrValidationAsync("não está cadastrada", "menu E-mail");
    }
}

internal static class EmailProblemAssertions
{
    /// <summary>A recusa da proposta sai como 400; o texto precisa citar o que está errado e o que fazer.</summary>
    public static async Task AssertProblemOrValidationAsync(this HttpResponseMessage response, string first, string second, bool ignoreCase = false)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var body = string.Join(" ", json.RootElement.GetProperty("errors").EnumerateObject().SelectMany(e => e.Value.EnumerateArray()).Select(m => m.GetString()));
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        Assert.Contains(first, body, comparison);
        Assert.Contains(second, body, comparison);
    }
}
