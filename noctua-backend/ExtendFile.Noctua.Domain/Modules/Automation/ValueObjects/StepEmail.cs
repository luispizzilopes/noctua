using ExtendFile.Noctua.Domain.Modules.Email.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// O envio de uma etapa do tipo E-mail: conta, destinatários e, opcionalmente, um modelo cadastrado. Sem modelo, o texto é a
/// instrução da etapa: texto simples ou, com <paramref name="Format"/> HTML, o HTML escrito na própria etapa. <see cref="Guid.Empty"/> em <paramref name="AccountId"/> é "ainda não escolhida":
/// salva como rascunho, mas bloqueia a ativação.
/// </summary>
/// <param name="Format">Só sem modelo: formato da mensagem escrita na etapa. Com modelo vale o formato dele.</param>
/// <param name="Subject">Com modelo, sobrescreve o assunto dele; sem modelo, é o assunto da mensagem.</param>
public sealed record StepEmail(
    Guid AccountId,
    IReadOnlyList<string> Recipients,
    Guid? TemplateId = null,
    string? Subject = null,
    EmailFormat Format = EmailFormat.PlainText);
