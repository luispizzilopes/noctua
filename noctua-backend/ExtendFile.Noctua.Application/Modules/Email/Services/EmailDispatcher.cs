using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Email.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Email.Services;

/// <summary>
/// Monta e envia o e-mail de uma execução que terminou: carrega o conteúdo (modelo ou mensagem simples), troca os marcadores,
/// mascara segredos e entrega à conta SMTP. Também abre a conexão das contas (decifrando a senha só aqui) para o envio de teste.
/// </summary>
public class EmailDispatcher
{
    public const string DefaultSubject = "{automacao} — {execucao.estado}";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IEmailSender _sender;
    private readonly ISecretProtector _protector;
    private readonly ISecretMaskerFactory _maskerFactory;
    private readonly IInstanceTimeZoneProvider _timeZone;
    private readonly IClock _clock;

    public EmailDispatcher(
        IUnitOfWork unitOfWork, IEmailSender sender, ISecretProtector protector, ISecretMaskerFactory maskerFactory,
        IInstanceTimeZoneProvider timeZone, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _sender = sender;
        _protector = protector;
        _maskerFactory = maskerFactory;
        _timeZone = timeZone;
        _clock = clock;
    }

    public ErrorOr<SmtpConnection> Connect(EmailAccount account)
    {
        string? password = null;
        if (account.HasPassword)
        {
            if (!_protector.TryUnprotect(account.EncryptedPassword!, out var plain))
                return EmailErrors.PasswordUnreadable(account.Name);
            password = plain;
        }

        return new SmtpConnection(account.Host, account.Port, account.Security, account.Username, password, account.FromAddress, account.FromName);
    }

    public async Task<ErrorOr<Success>> SendTestAsync(EmailAccount account, string to, CancellationToken cancellationToken)
    {
        var recipient = to?.Trim() ?? string.Empty;
        if (!EmailAddress.IsValid(recipient))
            return EmailErrors.RecipientInvalid(recipient);

        var connection = Connect(account);
        if (connection.IsError)
            return connection.Errors;

        var email = new OutgoingEmail(
            [recipient], "Teste de envio do Noctua",
            $"Se você recebeu esta mensagem, a conta \"{account.Name}\" está pronta para as automações enviarem e-mail.\n\nEnviado em {_clock.UtcNow:dd/MM/yyyy HH:mm} UTC.",
            EmailFormat.PlainText);

        return await _sender.SendAsync(connection.Value, email, cancellationToken);
    }

    /// <summary>Envia o e-mail da regra para a execução. Qualquer problema (conta, modelo ou SMTP) volta como erro, nunca exceção.</summary>
    public async Task<ErrorOr<Success>> SendForRunAsync(AutomationEmail rule, Run run, CancellationToken cancellationToken)
    {
        var account = await _unitOfWork.EmailAccountRepository.GetByIdAsync(rule.AccountId, cancellationToken);
        if (account is null)
            return EmailErrors.AccountNotFound;

        var connection = Connect(account);
        if (connection.IsError)
            return connection.Errors;

        string subjectText, bodyText;
        EmailFormat format;
        if (rule.TemplateId is { } templateId)
        {
            var template = await _unitOfWork.EmailTemplateRepository.GetReadOnlyAsync(templateId, cancellationToken);
            if (template is null)
                return EmailErrors.TemplateNotFound;

            subjectText = rule.Subject ?? template.Subject;
            bodyText = template.Body;
            format = template.Format;
        }
        else
        {
            subjectText = rule.Subject ?? DefaultSubject;
            bodyText = rule.Message ?? string.Empty;
            format = EmailFormat.PlainText;
        }

        var context = await BuildContextAsync(run, cancellationToken);
        var masker = await _maskerFactory.CreateAsync(cancellationToken);

        var subject = masker.Mask(EmailRenderer.RenderSubject(subjectText, context));
        if (run.IsTest)
            subject = $"[teste] {subject}";
        AutomationDocument? definition = null;
        if (run.DefinitionSnapshotJson is { Length: > 0 } json && AutomationSnapshots.Deserialize(json) is { IsError: false } parsed)
            definition = parsed.Value;
        var htmlFields = EmailHtmlFields.From(definition);
        var body = masker.Mask(EmailRenderer.Render(bodyText, format, context, htmlFields));

        return await _sender.SendAsync(connection.Value, new OutgoingEmail(rule.Recipients, subject, body, format), cancellationToken);
    }

    /// <summary>Dados de exemplo para a prévia de um modelo.</summary>
    public async Task<EmailRenderContext> BuildSampleContextAsync(CancellationToken cancellationToken)
    {
        var zone = await _timeZone.GetAsync(cancellationToken);
        return new EmailRenderContext(
            "Resumo diário de pendências", Guid.Empty, "Concluída", null,
            "- coletar: 12 itens encontrados\n- resumir: resumo gerado e enviado",
            TimeZoneInfo.ConvertTimeFromUtc(_clock.UtcNow, zone), TimeSpan.FromSeconds(95),
            new Dictionary<string, string>(), new Dictionary<string, StepOutput>());
    }

    private async Task<EmailRenderContext> BuildContextAsync(Run run, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var zone = await _timeZone.GetAsync(cancellationToken);
        var result = RunResultAssembler.Assemble(run, now);
        var finished = run.FinishedAtUtc ?? now;

        var summary = string.Join('\n', result.Steps
            .Where(s => !string.IsNullOrWhiteSpace(s.Summary ?? s.Failure))
            .Select(s => $"- {s.StepKey}: {(s.Summary ?? s.Failure)!.Trim()}"));

        return new EmailRenderContext(
            run.AutomationName, run.Id, StateLabel(run.State), run.Reason, summary,
            TimeZoneInfo.ConvertTimeFromUtc(finished, zone), TimeSpan.FromMilliseconds(result.DurationMs),
            run.Variables, RunOutputs.Latest(run));
    }

    public static string StateLabel(RunState state) => state switch
    {
        RunState.Completed => "Concluída",
        RunState.CompletedWithoutAction => "Concluída sem ação",
        RunState.CompletedWithFailures => "Concluída com falhas",
        RunState.Failed => "Falhou",
        RunState.Rejected => "Rejeitada",
        RunState.Expired => "Expirada",
        RunState.Cancelled => "Cancelada",
        RunState.Skipped => "Pulada",
        _ => state.ToString()
    };
}
