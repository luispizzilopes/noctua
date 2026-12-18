using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Email.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Tests.Domain;

public class EmailDomainTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

    private static EmailAccount Account(string? password = "cifrada", string? username = "robo@exemplo.com")
        => EmailAccount.Create("Principal", "smtp.exemplo.com", 587, EmailSecurity.StartTls, username, password, "robo@exemplo.com", "Noctua", Now).Value;

    private static EmailRenderContext Context(
        string state = "Concluída", string summary = "- coleta: ok", IReadOnlyDictionary<string, StepOutput>? steps = null,
        IReadOnlyDictionary<string, string>? variables = null)
        => new("Resumo <diário>", Guid.Parse("11111111-1111-1111-1111-111111111111"), state, "motivo", summary,
            new DateTime(2026, 12, 17, 9, 30, 0), TimeSpan.FromSeconds(95), variables ?? new Dictionary<string, string>(),
            steps ?? new Dictionary<string, StepOutput>());

    // ---------- campos HTML

    [Fact]
    public void Html_field_enters_the_html_email_unescaped_but_other_fields_stay_escaped()
    {
        var steps = new Dictionary<string, StepOutput>
        {
            ["pesquisa"] = new("ok", "{\"boletim_html\":\"<h1>Oi</h1><script>x()</script><a href=\\\"javascript:y()\\\" onclick=\\\"z()\\\">l</a>\",\"texto\":\"<b>x</b>\"}")
        };
        var raw = new HashSet<string> { "pesquisa.boletim_html" };

        var body = EmailRenderer.Render("{etapas.pesquisa.boletim_html}|{etapas.pesquisa.texto}", EmailFormat.Html, Context(steps: steps), raw);

        Assert.Contains("<h1>Oi</h1>", body);
        Assert.DoesNotContain("<script", body);
        Assert.DoesNotContain("onclick", body);
        Assert.DoesNotContain("javascript:", body);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", body);
    }

    [Fact]
    public void Without_the_html_type_the_field_is_still_escaped()
    {
        var steps = new Dictionary<string, StepOutput> { ["pesquisa"] = new("ok", "{\"boletim_html\":\"<h1>Oi</h1>\"}") };

        Assert.Contains("&lt;h1&gt;", EmailRenderer.Render("{etapas.pesquisa.boletim_html}", EmailFormat.Html, Context(steps: steps)));
    }

    // ---------- conta

    [Fact]
    public void Account_trims_fields_and_keeps_the_encrypted_password()
    {
        var account = EmailAccount.Create("  Principal ", " smtp.exemplo.com ", 465, EmailSecurity.SslOnConnect, " robo@exemplo.com ", "cifrada", " robo@exemplo.com ", " ", Now).Value;

        Assert.Equal("Principal", account.Name);
        Assert.Equal("smtp.exemplo.com", account.Host);
        Assert.Equal("robo@exemplo.com", account.Username);
        Assert.Null(account.FromName);
        Assert.True(account.HasPassword);
    }

    [Theory]
    [InlineData("", "smtp.exemplo.com", 587, "robo@exemplo.com", "Email.AccountName")]
    [InlineData("A", "", 587, "robo@exemplo.com", "Email.Host")]
    [InlineData("A", "https://smtp.exemplo.com", 587, "robo@exemplo.com", "Email.Host")]
    [InlineData("A", "smtp exemplo", 587, "robo@exemplo.com", "Email.Host")]
    [InlineData("A", "smtp.exemplo.com", 0, "robo@exemplo.com", "Email.Port")]
    [InlineData("A", "smtp.exemplo.com", 70000, "robo@exemplo.com", "Email.Port")]
    [InlineData("A", "smtp.exemplo.com", 587, "sem-arroba", "Email.FromAddress")]
    public void Account_rejects_invalid_fields(string name, string host, int port, string from, string code)
    {
        var result = EmailAccount.Create(name, host, port, EmailSecurity.StartTls, null, null, from, null, Now);

        Assert.True(result.IsError);
        Assert.Contains(result.Errors, e => e.Code == code);
    }

    [Fact]
    public void Account_without_username_cannot_hold_a_password()
    {
        var result = EmailAccount.Create("A", "smtp.exemplo.com", 25, EmailSecurity.None, null, "cifrada", "robo@exemplo.com", null, Now);

        Assert.Contains(result.Errors, e => e.Code == "Email.Password");
    }

    [Fact]
    public void Updating_with_a_null_password_keeps_it_and_with_an_empty_one_removes_it()
    {
        var account = Account();

        Assert.False(account.Update("Principal", "smtp.exemplo.com", 587, EmailSecurity.StartTls, "robo@exemplo.com", null, "robo@exemplo.com", null, Now).IsError);
        Assert.Equal("cifrada", account.EncryptedPassword);

        Assert.False(account.Update("Principal", "smtp.exemplo.com", 587, EmailSecurity.StartTls, "robo@exemplo.com", "", "robo@exemplo.com", null, Now).IsError);
        Assert.False(account.HasPassword);
    }

    [Fact]
    public void Removing_the_username_drops_the_stored_password()
    {
        var account = Account();

        var result = account.Update("Principal", "smtp.exemplo.com", 25, EmailSecurity.None, null, null, "robo@exemplo.com", null, Now);

        Assert.False(result.IsError);
        Assert.False(account.HasPassword);
    }

    // ---------- modelo

    [Fact]
    public void Template_requires_name_subject_and_body_and_a_single_line_subject()
    {
        var result = EmailTemplate.Create("", null, "linha 1\nlinha 2", " ", EmailFormat.PlainText, Now);

        Assert.Contains(result.Errors, e => e.Code == "Email.TemplateName");
        Assert.Contains(result.Errors, e => e.Code == "Email.Subject");
        Assert.Contains(result.Errors, e => e.Code == "Email.BodyRequired");
    }

    [Fact]
    public void Template_keeps_the_html_body_untouched()
    {
        var template = EmailTemplate.Create(" Resumo ", null, "Assunto", "<h1>{automacao}</h1>", EmailFormat.Html, Now).Value;

        Assert.Equal("Resumo", template.Name);
        Assert.Equal("<h1>{automacao}</h1>", template.Body);
    }

    // ---------- envio da automação

    private static ErrorOr.ErrorOr<AutomationEmail> Rule(
        string[]? recipients = null, Guid? templateId = null, string? message = "Olá", EmailSendOn sendOn = EmailSendOn.Always)
        => AutomationEmail.Create(Guid.NewGuid(), true, Guid.NewGuid(), recipients ?? ["a@exemplo.com"], sendOn, null, templateId, message, Now);

    [Fact]
    public void Rule_needs_recipients_and_exactly_one_kind_of_content()
    {
        Assert.Contains(Rule(recipients: []).Errors, e => e.Code == "Email.Recipients");
        Assert.Contains(Rule(templateId: Guid.NewGuid()).Errors, e => e.Code == "Email.Content");
        Assert.Contains(Rule(message: null).Errors, e => e.Code == "Email.Content");
        Assert.False(Rule(templateId: Guid.NewGuid(), message: null).IsError);
        Assert.False(Rule().IsError);
    }

    [Fact]
    public void Rule_rejects_invalid_and_too_many_recipients_and_dedupes_the_rest()
    {
        Assert.Contains(Rule(recipients: ["isso-nao-e-email"]).Errors, e => e.Code == "Email.Recipient");
        Assert.Contains(Rule(recipients: Enumerable.Range(0, 21).Select(i => $"u{i}@exemplo.com").ToArray()).Errors, e => e.Code == "Email.Recipients");

        var rule = Rule(recipients: ["a@exemplo.com", "A@Exemplo.com", " b@exemplo.com "]).Value;
        Assert.Equal(["a@exemplo.com", "b@exemplo.com"], rule.Recipients);
    }

    [Theory]
    [InlineData(EmailSendOn.Always, RunState.Completed, true)]
    [InlineData(EmailSendOn.Always, RunState.Failed, true)]
    [InlineData(EmailSendOn.Always, RunState.Cancelled, false)]
    [InlineData(EmailSendOn.Always, RunState.Skipped, false)]
    [InlineData(EmailSendOn.OnSuccess, RunState.Completed, true)]
    [InlineData(EmailSendOn.OnSuccess, RunState.CompletedWithoutAction, true)]
    [InlineData(EmailSendOn.OnSuccess, RunState.CompletedWithFailures, false)]
    [InlineData(EmailSendOn.OnSuccess, RunState.Failed, false)]
    [InlineData(EmailSendOn.OnFailure, RunState.Failed, true)]
    [InlineData(EmailSendOn.OnFailure, RunState.CompletedWithFailures, true)]
    [InlineData(EmailSendOn.OnFailure, RunState.Completed, false)]
    public void Rule_sends_only_for_the_chosen_results(EmailSendOn sendOn, RunState state, bool expected)
        => Assert.Equal(expected, Rule(sendOn: sendOn).Value.ShouldSendFor(state));

    [Fact]
    public void Rule_records_the_last_result_of_the_dispatch()
    {
        var rule = Rule().Value;

        rule.RecordFailure("o servidor recusou o usuário ou a senha.", Now);
        Assert.Equal("o servidor recusou o usuário ou a senha.", rule.LastError);

        rule.RecordSent(Now.AddMinutes(1));
        Assert.Null(rule.LastError);
        Assert.Equal(Now.AddMinutes(1), rule.LastSentAtUtc);
    }

    // ---------- marcadores

    [Fact]
    public void Renderer_fills_the_run_placeholders_in_plain_text_without_escaping()
    {
        var text = EmailRenderer.Render(
            "{automacao} — {execucao.estado} em {execucao.data} às {execucao.hora} ({execucao.duracao})\n{execucao.resumo}",
            EmailFormat.PlainText, Context());

        Assert.Equal("Resumo <diário> — Concluída em 17/12/2026 às 09:30 (1min 35s)\n- coleta: ok", text);
    }

    [Fact]
    public void Renderer_escapes_values_and_turns_newlines_into_breaks_in_html_only()
    {
        var html = EmailRenderer.Render("<p>{automacao}</p><p>{execucao.resumo}</p>", EmailFormat.Html, Context(summary: "a & b\nc"));

        Assert.Equal("<p>Resumo &lt;diário&gt;</p><p>a &amp; b<br>c</p>", html);
    }

    [Fact]
    public void Renderer_reads_step_summaries_fields_and_variables()
    {
        var steps = new Dictionary<string, StepOutput>
        {
            ["coleta"] = new("Achei 3", """{"total":3,"titulo":"Notícias"}""")
        };
        var text = EmailRenderer.Render(
            "{etapas.coleta} | {etapas.coleta.resumo} | {etapas.coleta.total} | {etapas.coleta.titulo} | {variaveis.cliente}",
            EmailFormat.PlainText, Context(steps: steps, variables: new Dictionary<string, string> { ["cliente"] = "Acme" }));

        Assert.Equal("Achei 3 | Achei 3 | 3 | Notícias | Acme", text);
    }

    [Fact]
    public void Renderer_leaves_unknown_placeholders_and_never_resolves_secrets()
    {
        var text = EmailRenderer.Render(
            "{segredos.TOKEN} {etapas.nada.campo} {variaveis.nao_existe} {outra} {execucao.inexistente}", EmailFormat.PlainText, Context());

        Assert.Equal("{segredos.TOKEN} {etapas.nada.campo} {variaveis.nao_existe} {outra} {execucao.inexistente}", text);
    }

    [Fact]
    public void Renderer_does_not_read_a_substituted_value_as_a_placeholder()
    {
        var text = EmailRenderer.Render("{execucao.resumo}", EmailFormat.PlainText, Context(summary: "{automacao}"));

        Assert.Equal("{automacao}", text);
    }

    [Fact]
    public void Subject_is_a_single_unescaped_line()
    {
        var subject = EmailRenderer.RenderSubject("{automacao}: {execucao.resumo}", Context(summary: "a\r\nb"));

        Assert.Equal("Resumo <diário>: a b", subject);
    }

    [Theory]
    [InlineData("a@b.com", true)]
    [InlineData("nome.sobrenome+tag@sub.exemplo.com.br", true)]
    [InlineData("sem-arroba", false)]
    [InlineData("a@b", false)]
    [InlineData("a b@c.com", false)]
    [InlineData("Nome <a@b.com>", false)]
    [InlineData("a@b.com, c@d.com", false)]
    [InlineData("", false)]
    public void Email_address_check(string address, bool expected) => Assert.Equal(expected, EmailAddress.IsValid(address));
}
