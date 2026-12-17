using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>A etapa do tipo E-mail no fluxo: salvar, ativar e executar pelo pipeline real, sem chamar o Claude.</summary>
public class EmailStepTests : IAsyncLifetime
{
    private const string Password = "senha-smtp-da-etapa-7Q";

    private RunEngineKit _kit = null!;
    private readonly ScriptedClaudeRunner _claude = new();
    private HttpClient Client => _kit.Client;
    private RecordingEmailSender Smtp => _kit.Email;

    public async Task InitializeAsync()
    {
        _kit = await CreatePipelineAsync(new PipelineOptions { Runner = _claude });
        await _kit.SetLimitsAsync();
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private async Task<Guid> AccountAsync()
        => (await ReadAsync(await Client.PostAsJsonAsync("/api/v1/email-accounts", new
        {
            name = "Principal", host = "smtp.exemplo.com", port = 587, security = "StartTls", username = "robo@exemplo.com",
            password = Password, fromAddress = "robo@exemplo.com", fromName = "Noctua"
        }))).GetProperty("id").GetGuid();

    private async Task<Guid> TemplateAsync(string body = "<p>{automacao}</p><p>{execucao.resumo}</p>")
        => (await ReadAsync(await Client.PostAsJsonAsync("/api/v1/email-templates",
            new { name = "Aviso", subject = "Aviso de {automacao}", body, format = "Html" }))).GetProperty("id").GetGuid();

    private static Dictionary<string, object?> EmailStep(
        string key, Guid? account, string? message = null, Guid? template = null, string? subject = null, string[]? to = null,
        string? next = null, int? retries = null)
    {
        var step = Step(key, instruction: message ?? string.Empty, type: "Email", to: next, maxRetries: retries);
        step["email"] = new { accountId = account ?? Guid.Empty, recipients = to ?? ["ana@exemplo.com", "bia@exemplo.com"], templateId = template, subject };
        return step;
    }

    private async Task<HttpResponseMessage> PostAutomationAsync(object[] steps, object[]? variables = null, bool triggers = true)
        => await Client.PostAsJsonAsync("/api/v1/automations", new
        {
            name = "Aviso " + Guid.NewGuid().ToString("N")[..6],
            steps,
            variables,
            triggers = triggers ? new object[] { new { schedule = new { type = "Manual" } } } : [],
            destination = new { kind = "Board", id = await _kit.CreateBoardAsync() }
        });

    private async Task<Guid> ActiveAutomationAsync(object[] steps, object[]? variables = null, string name = "Aviso")
    {
        var response = await _kit.Client.PostAsJsonAsync("/api/v1/automations", new
        {
            name, steps, variables,
            triggers = new object[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = await _kit.CreateBoardAsync() }
        });
        var id = (await ReadAsync(response)).GetProperty("id").GetGuid();
        var activated = await Client.PostAsync($"/api/v1/automations/{id}/activate", null);
        Assert.True(activated.IsSuccessStatusCode, await activated.Content.ReadAsStringAsync());
        return id;
    }

    private async Task<(Guid RunId, RunState State)> RunAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(created.IsError, created.IsError ? created.FirstError.Description : "");
        for (var guard = 0; guard < 30; guard++)
        {
            var run = await _kit.AdvanceAsync(created.Value.Id);
            if (run.State is not (RunState.Queued or RunState.Running))
                return (created.Value.Id, run.State);
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        throw new InvalidOperationException("A execução não terminou.");
    }

    private static async Task<string[]> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name).ToArray();
    }

    // ---------- salvar e ativar

    [Fact]
    public async Task An_email_step_can_be_saved_incomplete_but_cannot_be_activated()
    {
        var response = await PostAutomationAsync([EmailStep("avisar", account: null, message: "Oi", to: [])]);
        var created = await ReadAsync(response);

        var problems = created.GetProperty("activationProblems").EnumerateArray().Select(p => p.ToString()).ToList();
        Assert.Contains(problems, p => p.Contains("conta de e-mail"));
        Assert.Contains(problems, p => p.Contains("destinatário"));

        var id = created.GetProperty("id").GetGuid();
        var fields = await ErrorsAsync(await Client.PostAsync($"/api/v1/automations/{id}/activate", null));
        Assert.Contains("steps[0].email.accountId", fields);
        Assert.Contains("steps[0].email.recipients", fields);
    }

    [Fact]
    public async Task An_email_only_automation_activates_even_when_claude_is_not_ready()
    {
        var account = await AccountAsync();

        var id = await ActiveAutomationAsync([EmailStep("avisar", account, "Olá")]);

        Assert.Equal("Active", await _kit.AutomationStatusAsync(id));
    }

    [Fact]
    public async Task Invalid_recipients_a_template_with_a_message_and_secrets_are_refused_when_saving()
    {
        var account = await AccountAsync();
        var template = await TemplateAsync();

        Assert.Contains("steps[0].email.recipients", await ErrorsAsync(await PostAutomationAsync(
            [EmailStep("avisar", account, "Oi", to: ["isso-nao-e-email"])])));
        Assert.Contains("steps[0].instruction", await ErrorsAsync(await PostAutomationAsync(
            [EmailStep("avisar", account, "texto", template: template)])));
        Assert.Contains("steps[0].instruction", await ErrorsAsync(await PostAutomationAsync(
            [EmailStep("avisar", account, "Token: {segredos.GH_TOKEN}")])));
    }

    [Fact]
    public async Task Only_email_steps_can_carry_email_settings()
    {
        var step = Step("pesquisa");
        step["email"] = new { accountId = Guid.NewGuid(), recipients = new[] { "a@exemplo.com" } };

        Assert.Contains("steps[0].email", await ErrorsAsync(await PostAutomationAsync([step])));
    }

    [Fact]
    public async Task Activation_checks_that_the_account_and_the_template_still_exist()
    {
        var account = await AccountAsync();
        var template = await TemplateAsync();
        var created = await ReadAsync(await PostAutomationAsync([EmailStep("avisar", account, template: template)]));
        var id = created.GetProperty("id").GetGuid();

        // Conta e modelo existem: ativa.
        var ok = await Client.PostAsync($"/api/v1/automations/{id}/activate", null);
        Assert.True(ok.IsSuccessStatusCode, await ok.Content.ReadAsStringAsync());

        // Uma conta que nunca existiu bloqueia.
        var ghost = await ReadAsync(await PostAutomationAsync([EmailStep("avisar", Guid.NewGuid(), "Oi")]));
        Assert.Contains(ghost.GetProperty("activationProblems").EnumerateArray(), p => p.ToString().Contains("não existe mais"));
    }

    // ---------- execução

    [Fact]
    public async Task The_step_sends_the_simple_message_with_variables_without_calling_claude()
    {
        var account = await AccountAsync();
        var id = await ActiveAutomationAsync(
            [EmailStep("avisar", account, "Relatório de {cliente}.")],
            variables: [new { name = "cliente", defaultValue = "Acme" }], name: "Relatório");

        var (runId, state) = await RunAsync(id);

        Assert.Equal(RunState.Completed, state);
        var (connection, email) = Assert.Single(Smtp.Sent);
        Assert.Equal(Password, connection.Password);
        Assert.Equal(["ana@exemplo.com", "bia@exemplo.com"], email.To);
        Assert.Equal("Relatório — AVISAR", email.Subject);
        Assert.Equal("Relatório de Acme.", email.Body);
        Assert.Equal(EmailFormat.PlainText, email.Format);
        Assert.Empty(_claude.Invocations);
        Assert.NotEqual(Guid.Empty, runId);
    }

    [Fact]
    public async Task The_step_uses_a_template_with_a_custom_subject()
    {
        var account = await AccountAsync();
        var template = await TemplateAsync();
        var id = await ActiveAutomationAsync([EmailStep("avisar", account, template: template, subject: "Assunto da etapa")], name: "Relatório");

        var (_, state) = await RunAsync(id);

        Assert.Equal(RunState.Completed, state);
        var (_, email) = Assert.Single(Smtp.Sent);
        Assert.Equal(EmailFormat.Html, email.Format);
        Assert.Equal("Assunto da etapa", email.Subject);
        Assert.StartsWith("<p>Relatório</p>", email.Body);
    }

    [Fact]
    public async Task A_later_email_step_can_use_the_result_fields_of_an_earlier_one()
    {
        var account = await AccountAsync();
        var id = await ActiveAutomationAsync(
        [
            EmailStep("primeiro", account, "Primeiro.", subject: "Assunto original", to: ["ana@exemplo.com"], next: "segundo"),
            EmailStep("segundo", account, "Antes eu enviei \"{etapas.primeiro.assunto}\": {etapas.primeiro}")
        ]);

        var (_, state) = await RunAsync(id);

        Assert.Equal(RunState.Completed, state);
        Assert.Equal(2, Smtp.Sent.Count);
        Assert.Equal("Antes eu enviei \"Assunto original\": E-mail enviado para ana@exemplo.com.", Smtp.Sent[1].Email.Body);
    }

    [Fact]
    public async Task A_smtp_failure_fails_the_step_with_the_reason_and_no_password()
    {
        var account = await AccountAsync();
        var id = await ActiveAutomationAsync([EmailStep("avisar", account, "Oi", retries: 0)]);
        Smtp.FailWith = "o servidor recusou o usuário ou a senha.";

        var (runId, state) = await RunAsync(id);

        Assert.Equal(RunState.Failed, state);
        var run = await _kit.GetRunAsync(runId);
        Assert.Contains("recusou o usuário ou a senha", run.Reason);
        Assert.DoesNotContain(Password, JsonSerializer.Serialize(run));
        Assert.Empty(Smtp.Sent);
    }

    [Fact]
    public async Task A_deleted_account_fails_the_step_as_a_configuration_error()
    {
        var account = await AccountAsync();
        var id = await ActiveAutomationAsync([EmailStep("avisar", account, "Oi", retries: 0)]);
        // A exclusão é recusada enquanto a conta é usada só por configuração salva à parte; aqui a etapa a referencia por id e
        // a conta some direto do banco para simular a corrupção.
        await _kit.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ExtendFile.Noctua.Infrastructure.Context.AppDbContext>();
            await db.Database.ExecuteSqlRawAsync("DELETE FROM EmailAccounts");
            return 0;
        });

        var (_, state) = await RunAsync(id);

        Assert.Equal(RunState.Failed, state);
        Assert.Empty(Smtp.Sent);
    }

    [Fact]
    public async Task A_test_run_marks_the_subject()
    {
        var account = await AccountAsync();
        var created = await ReadAsync(await PostAutomationAsync([EmailStep("avisar", account, "Oi")], triggers: false));
        var id = created.GetProperty("id").GetGuid();

        var run = await ReadAsync(await Client.PostAsJsonAsync($"/api/v1/automations/{id}/test", new { }));
        for (var guard = 0; guard < 30; guard++)
        {
            var state = (await _kit.AdvanceAsync(run.GetProperty("id").GetGuid())).State;
            if (state is not (RunState.Queued or RunState.Running))
                break;
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.StartsWith("[teste] ", Assert.Single(Smtp.Sent).Email.Subject);
    }
}
