using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Email.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Application.Modules.Email.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>
/// Etapa do tipo E-mail: não chama o Claude. Monta a mensagem com o que as etapas anteriores produziram e envia pela conta
/// escolhida. É o primeiro passo da cadeia e encerra a etapa; nas demais, não faz nada.
/// <list type="bullet">
/// <item>Mensagem escrita na etapa (a instrução; texto simples ou HTML, com os valores escapados no HTML): mesmos marcadores de qualquer instrução (<c>{variavel}</c>, <c>{item}</c>,
/// <c>{etapas.chave.campo}</c>, <c>{execucao.data}</c>), com erro de configuração para o que não existir. Segredos não entram.</item>
/// <item>Modelo cadastrado: marcadores de e-mail (<c>{automacao}</c>, <c>{execucao.resumo}</c>…), com o resumo do que já rodou.</item>
/// </list>
/// Falha de SMTP é temporária (nova tentativa, RN-E06); conta ou texto inválidos são de configuração.
/// </summary>
public sealed class SendEmailStep : IStepPipelineStep
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEmailSender _sender;
    private readonly EmailDispatcher _dispatcher;

    public SendEmailStep(IUnitOfWork unitOfWork, IEmailSender sender, EmailDispatcher dispatcher)
    {
        _unitOfWork = unitOfWork;
        _sender = sender;
        _dispatcher = dispatcher;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;
        if (request.Step.ActionType != ActionType.Email)
            return null;

        var email = request.Step.Email;
        if (email is null || email.AccountId == Guid.Empty || email.Recipients.Count == 0)
            return StepFailures.Configuration(context, "A etapa de e-mail precisa de conta e destinatários.");

        var account = await _unitOfWork.EmailAccountRepository.GetByIdAsync(email.AccountId, cancellationToken);
        if (account is null)
            return StepFailures.Configuration(context, "A conta de e-mail desta etapa não existe mais.");

        var connection = _dispatcher.Connect(account);
        if (connection.IsError)
            return StepFailures.Configuration(context, connection.FirstError.Description);

        string subject, body;
        EmailFormat format;
        if (email.TemplateId is { } templateId)
        {
            var template = await _unitOfWork.EmailTemplateRepository.GetReadOnlyAsync(templateId, cancellationToken);
            if (template is null)
                return StepFailures.Configuration(context, "O modelo de e-mail desta etapa não existe mais.");

            var render = BuildRenderContext(context);
            subject = EmailRenderer.RenderSubject(email.Subject ?? template.Subject, render);
            body = EmailRenderer.Render(template.Body, template.Format, render, EmailHtmlFields.From(request.Definition));
            format = template.Format;
        }
        else
        {
            var rendered = RenderMessage(context, request.Step.Instruction, email.Format);
            if (rendered.IsError)
                return StepFailures.Configuration(context, string.Join(" ", rendered.Errors.Select(e => e.Description)));

            var subjectText = email.Subject is { Length: > 0 }
                ? RenderMessage(context, email.Subject)
                : $"{request.AutomationName} — {request.Step.Name}";
            if (subjectText.IsError)
                return StepFailures.Configuration(context, string.Join(" ", subjectText.Errors.Select(e => e.Description)));

            subject = subjectText.Value.ReplaceLineEndings(" ").Trim();
            body = rendered.Value;
            format = email.Format;
        }

        // Tudo que sai passa pelo mascaramento (RN-P10), como o resultado e o log.
        subject = context.Masker.Mask(subject);
        body = context.Masker.Mask(body);
        if (request.IsTest)
            subject = $"[teste] {subject}";

        context.Log.Add("email", new { to = email.Recipients, subject, format = format.ToString() });

        var sent = await _sender.SendAsync(connection.Value, new OutgoingEmail(email.Recipients, subject, body, format), cancellationToken);
        if (sent.IsError)
            return StepFailures.Failed(context, new StepFailure(FailureKind.Temporary, sent.FirstError.Description));

        var summary = email.Recipients.Count == 1
            ? $"E-mail enviado para {email.Recipients[0]}."
            : $"E-mail enviado para {email.Recipients.Count} destinatários.";
        var fields = JsonSerializer.Serialize(
            new { destinatarios = email.Recipients, assunto = subject }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return StepOutcome.Succeeded(new StepOutput(summary, fields), context.BuildDetails());
    }

    private static ErrorOr.ErrorOr<string> RenderMessage(StepExecutionContext context, string text, EmailFormat format = EmailFormat.PlainText)
    {
        var request = context.Request;
        return InstructionRenderer.Render(text, new RenderContext(
            (request.Definition.Variables ?? []).Select(v => v.Name).ToList(),
            request.Variables, request.Item, request.PreviousOutputs, context.LocalNow,
            new Dictionary<string, string>()),
            format == EmailFormat.Html ? value => EmailRenderer.Escape(value, format) : null,
            EmailHtmlFields.From(request.Definition));
    }

    private static EmailRenderContext BuildRenderContext(StepExecutionContext context)
    {
        var request = context.Request;
        var summary = string.Join('\n', request.PreviousOutputs
            .Where(o => !string.IsNullOrWhiteSpace(o.Value.Summary))
            .Select(o => $"- {o.Key}: {o.Value.Summary.Trim()}"));

        return new EmailRenderContext(
            request.AutomationName, request.RunId, "Em andamento", null, summary, context.LocalNow, TimeSpan.Zero,
            request.Variables, request.PreviousOutputs, request.Item);
    }
}
