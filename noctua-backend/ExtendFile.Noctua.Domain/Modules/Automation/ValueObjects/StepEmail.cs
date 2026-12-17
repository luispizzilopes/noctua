namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// O envio de uma etapa do tipo E-mail: conta, destinatários e, opcionalmente, um modelo cadastrado. Sem modelo, o texto é a
/// instrução da etapa (a mensagem simples). <see cref="Guid.Empty"/> em <paramref name="AccountId"/> é "ainda não escolhida":
/// salva como rascunho, mas bloqueia a ativação.
/// </summary>
/// <param name="Subject">Com modelo, sobrescreve o assunto dele; sem modelo, é o assunto da mensagem.</param>
public sealed record StepEmail(
    Guid AccountId,
    IReadOnlyList<string> Recipients,
    Guid? TemplateId = null,
    string? Subject = null);
