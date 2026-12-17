using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Contas SMTP, modelos de e-mail e o envio ao fim das execuções, de ponta a ponta.</summary>
public class EmailApiTests : IAsyncLifetime
{
    private const string Password = "senha-smtp-Ultra_Secreta-9z";

    private RunEngineKit _kit = null!;
    private HttpClient Client => _kit.Client;
    private RecordingEmailSender Smtp => _kit.Email;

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

    private static object AccountBody(
        string name = "Principal", int port = 587, string? username = "robo@exemplo.com", string? password = Password, string security = "StartTls")
        => new { name, host = "smtp.exemplo.com", port, security, username, password, fromAddress = "robo@exemplo.com", fromName = "Noctua" };

    private async Task<JsonElement> CreateAccountAsync(string name = "Principal", string? password = Password)
        => await ReadAsync(await Client.PostAsJsonAsync("/api/v1/email-accounts", AccountBody(name, password: password)));

    private async Task<Guid> AccountIdAsync(string name = "Principal") => (await CreateAccountAsync(name)).GetProperty("id").GetGuid();

    private async Task<Guid> TemplateIdAsync(string name = "Resumo", string format = "Html", string body = "<h1>{automacao}</h1><p>{execucao.resumo}</p>")
        => (await ReadAsync(await Client.PostAsJsonAsync("/api/v1/email-templates",
            new { name, description = (string?)null, subject = "Resultado de {automacao}", body, format }))).GetProperty("id").GetGuid();

    private static object RuleBody(
        Guid accountId, Guid? templateId = null, string? message = null, string sendOn = "Always", bool enabled = true, string? subject = null,
        string[]? recipients = null)
        => new { enabled, accountId, recipients = recipients ?? ["ana@exemplo.com", "bia@exemplo.com"], sendOn, subject, templateId, message };

    private async Task<HttpResponseMessage> SaveRuleAsync(Guid automationId, object body)
        => await Client.PutAsJsonAsync($"/api/v1/automations/{automationId}/email", body);

    private async Task<Guid> AutomationAsync() => await _kit.CreateAutomationAsync(steps: [Step("coleta")]);

    private async Task<Guid> StartAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(created.IsError);
        return created.Value.Id;
    }

    private async Task FinishAsync(Guid runId)
    {
        for (var guard = 0; guard < 30; guard++)
        {
            var run = await _kit.AdvanceAsync(runId);
            if (run.State is not (RunState.Queued or RunState.Running))
                return;
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        throw new InvalidOperationException("A execução não terminou.");
    }

    private async Task<Guid> RunAsync(Guid automationId)
    {
        var runId = await StartAsync(automationId);
        await FinishAsync(runId);
        return runId;
    }

    private async Task<JsonElement> GetRuleAsync(Guid automationId)
        => await ReadAsync(await Client.GetAsync($"/api/v1/automations/{automationId}/email"));

    /// <summary>Erro de validação (400): o campo vem dentro de <c>errors</c>, pelo código do erro.</summary>
    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(field, out _), $"Sem erro em {field}: {json.RootElement}");
    }

    // ---------- contas

    [Fact]
    public async Task Creating_an_account_encrypts_the_password_and_never_echoes_it()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/email-accounts", AccountBody());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Password, body);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("smtp.exemplo.com", json.RootElement.GetProperty("host").GetString());
        Assert.Equal("StartTls", json.RootElement.GetProperty("security").GetString());
        Assert.True(json.RootElement.GetProperty("hasPassword").GetBoolean());
        Assert.True(json.RootElement.GetProperty("readable").GetBoolean());
        Assert.False(json.RootElement.TryGetProperty("password", out _));
        Assert.False(json.RootElement.TryGetProperty("encryptedPassword", out _));

        var list = await (await Client.GetAsync("/api/v1/email-accounts")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(Password, list);
    }

    [Fact]
    public async Task The_database_never_holds_the_smtp_password_in_plaintext()
    {
        await CreateAccountAsync();

        await using (var scope = _kit.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.Database.SqlQueryRaw<string>("SELECT EncryptedPassword AS Value FROM EmailAccounts").SingleAsync();
            Assert.NotEqual(Password, stored);
            Assert.DoesNotContain(Password, stored);
        }

        var needle = Encoding.UTF8.GetBytes(Password);
        var paths = _kit.Factory.Services.GetRequiredService<NoctuaPaths>();
        foreach (var file in Directory.GetFiles(paths.Root, "noctua.db*"))
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            Assert.True(memory.ToArray().AsSpan().IndexOf(needle) < 0, $"Texto puro em {Path.GetFileName(file)}");
        }
    }

    [Fact]
    public async Task An_account_without_login_is_accepted()
    {
        var account = await ReadAsync(await Client.PostAsJsonAsync("/api/v1/email-accounts", AccountBody(port: 25, username: null, password: null, security: "None")));

        Assert.False(account.GetProperty("hasPassword").GetBoolean());
        Assert.True(account.GetProperty("readable").GetBoolean());
    }

    [Fact]
    public async Task Invalid_accounts_and_duplicate_names_are_refused()
    {
        await AssertInvalidAsync(await Client.PostAsJsonAsync("/api/v1/email-accounts", AccountBody(port: 0)), "Email.Port");

        await CreateAccountAsync();
        await (await Client.PostAsJsonAsync("/api/v1/email-accounts", AccountBody())).AssertProblemAsync(HttpStatusCode.Conflict, "Email.AccountNameInUse");

        await AssertInvalidAsync(await Client.PostAsJsonAsync("/api/v1/email-accounts", AccountBody("Outra", username: null)), "Email.Password");
    }

    [Fact]
    public async Task Updating_without_a_password_keeps_it_and_an_empty_one_removes_it()
    {
        var id = await AccountIdAsync();

        var kept = await ReadAsync(await Client.PutAsJsonAsync($"/api/v1/email-accounts/{id}", AccountBody(port: 465, password: null, security: "SslOnConnect")));
        Assert.Equal(465, kept.GetProperty("port").GetInt32());
        Assert.True(kept.GetProperty("hasPassword").GetBoolean());

        var removed = await ReadAsync(await Client.PutAsJsonAsync($"/api/v1/email-accounts/{id}", AccountBody(password: "", username: null)));
        Assert.False(removed.GetProperty("hasPassword").GetBoolean());
    }

    [Fact]
    public async Task The_test_message_goes_through_the_account_with_the_decrypted_password()
    {
        var id = await AccountIdAsync();

        var response = await Client.PostAsJsonAsync($"/api/v1/email-accounts/{id}/test", new { to = "eu@exemplo.com" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var (connection, email) = Assert.Single(Smtp.Sent);
        Assert.Equal(Password, connection.Password);
        Assert.Equal("smtp.exemplo.com", connection.Host);
        Assert.Equal(587, connection.Port);
        Assert.Equal(["eu@exemplo.com"], email.To);
    }

    [Fact]
    public async Task A_test_that_the_server_refuses_answers_502_with_the_reason()
    {
        var id = await AccountIdAsync();
        Smtp.FailWith = "o servidor recusou o usuário ou a senha.";

        var response = await Client.PostAsJsonAsync($"/api/v1/email-accounts/{id}/test", new { to = "eu@exemplo.com" });

        await response.AssertProblemAsync(HttpStatusCode.BadGateway, "Email.SendFailed");
        Assert.DoesNotContain(Password, await response.Content.ReadAsStringAsync());
        await AssertInvalidAsync(await Client.PostAsJsonAsync($"/api/v1/email-accounts/{id}/test", new { to = "invalido" }), "Email.Recipient");
    }

    // ---------- modelos

    [Fact]
    public async Task Templates_can_be_created_updated_listed_and_deleted()
    {
        var id = await TemplateIdAsync();

        var updated = await ReadAsync(await Client.PutAsJsonAsync($"/api/v1/email-templates/{id}",
            new { name = "Resumo v2", description = "Para o time", subject = "Novo", body = "Texto {automacao}", format = "PlainText" }));
        Assert.Equal("Resumo v2", updated.GetProperty("name").GetString());
        Assert.Equal("PlainText", updated.GetProperty("format").GetString());

        var list = await ReadAsync(await Client.GetAsync("/api/v1/email-templates"));
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/v1/email-templates/{id}")).StatusCode);
        await (await Client.GetAsync($"/api/v1/email-templates/{id}")).AssertProblemAsync(HttpStatusCode.NotFound, "Email.TemplateNotFound");
    }

    [Fact]
    public async Task Templates_validate_their_content_and_unique_names()
    {
        await TemplateIdAsync();

        await (await Client.PostAsJsonAsync("/api/v1/email-templates", new { name = "Resumo", subject = "a", body = "b", format = "Html" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Email.TemplateNameInUse");
        await AssertInvalidAsync(
            await Client.PostAsJsonAsync("/api/v1/email-templates", new { name = "Outro", subject = "", body = "b", format = "Html" }), "Email.SubjectRequired");
        await AssertInvalidAsync(
            await Client.PostAsJsonAsync("/api/v1/email-templates", new { name = "Outro", subject = "a", body = "", format = "Html" }), "Email.BodyRequired");
    }

    [Fact]
    public async Task Preview_fills_the_placeholders_with_sample_data()
    {
        var response = await ReadAsync(await Client.PostAsJsonAsync("/api/v1/email-templates/preview",
            new { subject = "{automacao} — {execucao.estado}", body = "<b>{automacao}</b> {nao_existe}", format = "Html" }));

        Assert.Equal("Resumo diário de pendências — Concluída", response.GetProperty("subject").GetString());
        Assert.Equal("<b>Resumo diário de pendências</b> {nao_existe}", response.GetProperty("body").GetString());
    }

    // ---------- envio da automação

    [Fact]
    public async Task A_rule_can_be_saved_read_replaced_and_removed()
    {
        var automation = await AutomationAsync();
        var account = await AccountIdAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/v1/automations/{automation}/email")).StatusCode);

        var saved = await ReadAsync(await SaveRuleAsync(automation, RuleBody(account, message: "Terminou: {execucao.estado}")));
        Assert.Equal(["ana@exemplo.com", "bia@exemplo.com"], saved.GetProperty("recipients").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal("Terminou: {execucao.estado}", saved.GetProperty("message").GetString());

        var template = await TemplateIdAsync();
        var replaced = await ReadAsync(await SaveRuleAsync(automation, RuleBody(account, templateId: template, sendOn: "OnFailure", recipients: ["ana@exemplo.com"])));
        Assert.Equal(template, replaced.GetProperty("templateId").GetGuid());
        Assert.Equal(JsonValueKind.Null, replaced.GetProperty("message").ValueKind);
        Assert.Equal("OnFailure", (await GetRuleAsync(automation)).GetProperty("sendOn").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/v1/automations/{automation}/email")).StatusCode);
        await (await Client.DeleteAsync($"/api/v1/automations/{automation}/email")).AssertProblemAsync(HttpStatusCode.NotFound, "Email.RuleNotFound");
    }

    [Fact]
    public async Task A_rule_needs_a_template_or_a_message_but_not_both_and_valid_recipients()
    {
        var automation = await AutomationAsync();
        var account = await AccountIdAsync();
        var template = await TemplateIdAsync();

        await AssertInvalidAsync(await SaveRuleAsync(automation, RuleBody(account)), "Email.Content");
        await AssertInvalidAsync(await SaveRuleAsync(automation, RuleBody(account, templateId: template, message: "oi")), "Email.Content");
        await AssertInvalidAsync(await SaveRuleAsync(automation, RuleBody(account, message: "oi", recipients: ["nao-e-email"])), "Email.Recipient");
        await AssertInvalidAsync(await SaveRuleAsync(automation, RuleBody(account, message: "oi", recipients: [])), "Email.Recipients");
    }

    [Fact]
    public async Task A_rule_must_point_to_existing_account_template_and_automation()
    {
        var automation = await AutomationAsync();
        var account = await AccountIdAsync();

        await (await SaveRuleAsync(automation, RuleBody(Guid.NewGuid(), message: "oi"))).AssertProblemAsync(HttpStatusCode.NotFound, "Email.AccountNotFound");
        await (await SaveRuleAsync(automation, RuleBody(account, templateId: Guid.NewGuid()))).AssertProblemAsync(HttpStatusCode.NotFound, "Email.TemplateNotFound");
        await (await SaveRuleAsync(Guid.NewGuid(), RuleBody(account, message: "oi"))).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.NotFound");
    }

    [Fact]
    public async Task An_account_or_template_in_use_cannot_be_deleted_until_the_rule_is_removed()
    {
        var automation = await AutomationAsync();
        var account = await AccountIdAsync();
        var template = await TemplateIdAsync();
        await SaveRuleAsync(automation, RuleBody(account, templateId: template));

        await (await Client.DeleteAsync($"/api/v1/email-accounts/{account}")).AssertProblemAsync(HttpStatusCode.Conflict, "Email.AccountInUse");
        await (await Client.DeleteAsync($"/api/v1/email-templates/{template}")).AssertProblemAsync(HttpStatusCode.Conflict, "Email.TemplateInUse");

        await Client.DeleteAsync($"/api/v1/automations/{automation}/email");

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/v1/email-accounts/{account}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/v1/email-templates/{template}")).StatusCode);
    }

    // ---------- disparo ao fim da execução

    [Fact]
    public async Task A_finished_run_sends_the_simple_message_with_the_placeholders_filled()
    {
        _kit.Executor.Script("coleta", StepOutcome.Succeeded(new StepOutput("Achei 3 itens.")));
        var automation = await _kit.CreateAutomationAsync("Resumo diário", steps: [Step("coleta")]);
        await SaveRuleAsync(automation, RuleBody(await AccountIdAsync(), message: "{automacao} terminou: {execucao.estado}.\n{etapas.coleta}"));

        await RunAsync(automation);

        var (connection, email) = Assert.Single(Smtp.Sent);
        Assert.Equal(Password, connection.Password);
        Assert.Equal(["ana@exemplo.com", "bia@exemplo.com"], email.To);
        Assert.Equal("Resumo diário — Concluída", email.Subject);
        Assert.Equal("Resumo diário terminou: Concluída.\nAchei 3 itens.", email.Body);
        Assert.Equal(EmailFormat.PlainText, email.Format);

        var rule = await GetRuleAsync(automation);
        Assert.NotEqual(JsonValueKind.Null, rule.GetProperty("lastSentAtUtc").ValueKind);
        Assert.Equal(JsonValueKind.Null, rule.GetProperty("lastError").ValueKind);
    }

    [Fact]
    public async Task A_html_template_is_sent_as_html_with_escaped_values_and_the_custom_subject_wins()
    {
        _kit.Executor.Script("coleta", StepOutcome.Succeeded(new StepOutput("a < b & c")));
        var automation = await _kit.CreateAutomationAsync("Resumo", steps: [Step("coleta")]);
        var template = await TemplateIdAsync();
        await SaveRuleAsync(automation, RuleBody(await AccountIdAsync(), templateId: template, subject: "Assunto próprio"));

        await RunAsync(automation);

        var (_, email) = Assert.Single(Smtp.Sent);
        Assert.Equal(EmailFormat.Html, email.Format);
        Assert.Equal("Assunto próprio", email.Subject);
        Assert.Equal("<h1>Resumo</h1><p>- coleta: a &lt; b &amp; c</p>", email.Body);
    }

    [Fact]
    public async Task The_template_subject_is_used_when_the_rule_has_none()
    {
        var automation = await _kit.CreateAutomationAsync("Resumo", steps: [Step("coleta")]);
        await SaveRuleAsync(automation, RuleBody(await AccountIdAsync(), templateId: await TemplateIdAsync()));

        await RunAsync(automation);

        Assert.Equal("Resultado de Resumo", Assert.Single(Smtp.Sent).Email.Subject);
    }

    [Fact]
    public async Task Only_the_chosen_results_send_and_a_disabled_rule_sends_nothing()
    {
        var onFailure = await _kit.CreateAutomationAsync("So falha", steps: [Step("coleta")]);
        var disabled = await _kit.CreateAutomationAsync("Desligada", steps: [Step("coleta")]);
        var account = await AccountIdAsync();
        await SaveRuleAsync(onFailure, RuleBody(account, message: "falhou", sendOn: "OnFailure"));
        await SaveRuleAsync(disabled, RuleBody(account, message: "oi", enabled: false));

        await RunAsync(onFailure);
        await RunAsync(disabled);
        Assert.Empty(Smtp.Sent);

        _kit.Executor.Script("coleta", StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "quebrou")));
        await RunAsync(onFailure);

        var (_, email) = Assert.Single(Smtp.Sent);
        Assert.Contains("Falhou", email.Subject);
    }

    [Fact]
    public async Task A_smtp_failure_is_recorded_on_the_rule_and_never_changes_the_run()
    {
        var automation = await _kit.CreateAutomationAsync("Resumo", steps: [Step("coleta")]);
        await SaveRuleAsync(automation, RuleBody(await AccountIdAsync(), message: "oi"));
        Smtp.FailWith = "o servidor recusou o usuário ou a senha.";

        var runId = await RunAsync(automation);

        Assert.Equal(RunState.Completed, await _kit.StateOfAsync(runId));
        var rule = await GetRuleAsync(automation);
        Assert.Contains("recusou o usuário ou a senha", rule.GetProperty("lastError").GetString());

        Smtp.FailWith = null;
        await RunAsync(automation);
        Assert.Equal(JsonValueKind.Null, (await GetRuleAsync(automation)).GetProperty("lastError").ValueKind);
        Assert.Single(Smtp.Sent);
    }

    [Fact]
    public async Task Secret_values_in_the_result_never_reach_the_email()
    {
        const string secret = "ghp_TokenQueVazouNoResumo_77";
        await Client.PostAsJsonAsync("/api/v1/secrets", new { name = "GH_TOKEN", value = secret });
        _kit.Executor.Script("coleta", StepOutcome.Succeeded(new StepOutput($"Usei o token {secret} para ler.")));
        var automation = await _kit.CreateAutomationAsync("Resumo", steps: [Step("coleta")]);
        await SaveRuleAsync(automation, RuleBody(await AccountIdAsync(), message: "{execucao.resumo}"));

        await RunAsync(automation);

        var (_, email) = Assert.Single(Smtp.Sent);
        Assert.DoesNotContain(secret, email.Body);
        Assert.Contains("••••", email.Body);
    }

    [Fact]
    public async Task A_test_run_is_marked_in_the_subject()
    {
        // Rascunho sem gatilhos: o único que aceita execução de teste (RN-A10).
        var automation = await _kit.CreateAutomationAsync("Resumo", steps: [Step("coleta")], triggers: [], activate: false);
        await SaveRuleAsync(automation, RuleBody(await AccountIdAsync(), message: "oi"));

        var run = await ReadAsync(await Client.PostAsJsonAsync($"/api/v1/automations/{automation}/test", new { }));
        await FinishAsync(run.GetProperty("id").GetGuid());

        Assert.StartsWith("[teste] ", Assert.Single(Smtp.Sent).Email.Subject);
    }
}
