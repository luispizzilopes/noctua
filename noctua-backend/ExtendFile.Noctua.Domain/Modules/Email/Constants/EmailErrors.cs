using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Email.Constants;

public static class EmailErrors
{
    // ---------- conta

    public static readonly Error AccountNotFound = Error.NotFound("Email.AccountNotFound", "Conta de e-mail não encontrada.");

    public static readonly Error AccountNameInUse = Error.Conflict("Email.AccountNameInUse", "Já existe uma conta de e-mail com esse nome.");

    public static readonly Error AccountNameInvalid = Error.Validation(
        "Email.AccountName", "O nome da conta é obrigatório (até 80 caracteres).");

    public static readonly Error HostInvalid = Error.Validation("Email.Host", "Informe o servidor SMTP (ex.: smtp.gmail.com).");

    public static readonly Error PortInvalid = Error.Validation("Email.Port", "A porta deve estar entre 1 e 65535.");

    public static readonly Error SecurityInvalid = Error.Validation("Email.Security", "Escolha o tipo de segurança da conexão.");

    public static readonly Error UsernameInvalid = Error.Validation("Email.Username", "O usuário deve ter no máximo 254 caracteres.");

    public static readonly Error PasswordWithoutUsername = Error.Validation(
        "Email.Password", "Informe o usuário da conta junto com a senha.");

    public static readonly Error FromAddressInvalid = Error.Validation(
        "Email.FromAddress", "O endereço do remetente não é um e-mail válido.");

    public static readonly Error FromNameInvalid = Error.Validation("Email.FromName", "O nome do remetente deve ter no máximo 100 caracteres.");

    public static Error AccountInUse(IEnumerable<string> automations) => Error.Conflict(
        "Email.AccountInUse", $"A conta é usada pelas automações: {string.Join(", ", automations)}.");

    public static Error PasswordUnreadable(string account) => Error.Validation(
        "Email.PasswordUnreadable",
        $"A senha da conta {account} está ilegível, provavelmente porque as chaves de proteção desta máquina são outras. Cadastre a senha de novo.");

    // ---------- modelo

    public static readonly Error TemplateNotFound = Error.NotFound("Email.TemplateNotFound", "Modelo de e-mail não encontrado.");

    public static readonly Error TemplateNameInUse = Error.Conflict("Email.TemplateNameInUse", "Já existe um modelo de e-mail com esse nome.");

    public static readonly Error TemplateNameInvalid = Error.Validation(
        "Email.TemplateName", "O nome do modelo é obrigatório (até 80 caracteres).");

    public static readonly Error TemplateDescriptionInvalid = Error.Validation(
        "Email.TemplateDescription", "A descrição deve ter no máximo 500 caracteres.");

    public static readonly Error SubjectInvalid = Error.Validation("Email.Subject", "O assunto deve ter no máximo 200 caracteres.");

    public static readonly Error SubjectRequired = Error.Validation("Email.SubjectRequired", "O assunto do modelo é obrigatório.");

    public static readonly Error BodyRequired = Error.Validation("Email.BodyRequired", "O corpo do e-mail é obrigatório.");

    public static readonly Error BodyTooLong = Error.Validation("Email.Body", "O corpo do e-mail deve ter no máximo 100.000 caracteres.");

    public static readonly Error FormatInvalid = Error.Validation("Email.Format", "Escolha texto simples ou HTML.");

    public static Error TemplateInUse(IEnumerable<string> automations) => Error.Conflict(
        "Email.TemplateInUse", $"O modelo é usado pelas automações: {string.Join(", ", automations)}.");

    // ---------- envio da automação

    public static readonly Error RuleNotFound = Error.NotFound("Email.RuleNotFound", "Esta automação não tem envio de e-mail configurado.");

    public static readonly Error RecipientsRequired = Error.Validation("Email.Recipients", "Informe ao menos um destinatário.");

    public static Error RecipientsTooMany(int max) => Error.Validation("Email.Recipients", $"Informe no máximo {max} destinatários.");

    public static Error RecipientInvalid(string address) => Error.Validation("Email.Recipient", $"\"{address}\" não é um e-mail válido.");

    public static readonly Error SendOnInvalid = Error.Validation("Email.SendOn", "Escolha quando enviar: sempre, só em sucesso ou só em falha.");

    public static readonly Error ContentRequired = Error.Validation(
        "Email.Content", "Escolha um modelo ou escreva uma mensagem simples.");

    public static readonly Error ContentAmbiguous = Error.Validation(
        "Email.Content", "Use um modelo ou uma mensagem simples, não os dois.");

    public static readonly Error MessageTooLong = Error.Validation("Email.Message", "A mensagem deve ter no máximo 20.000 caracteres.");

    // ---------- SMTP

    /// <summary>O servidor de e-mail recusou ou não respondeu (502): problema da conta ou da rede, não do Noctua.</summary>
    public static Error SendFailed(string reason) => Error.Custom(502, "Email.SendFailed", $"Não foi possível enviar o e-mail: {reason}");
}
