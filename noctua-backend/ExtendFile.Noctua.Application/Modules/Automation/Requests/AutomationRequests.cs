namespace ExtendFile.Noctua.Application.Modules.Automation.Requests;

/// <param name="TemplateKey">Chave de um modelo de <c>GET /automations/templates</c>.</param>
/// <param name="Name">Nome da nova automação; ausente: o nome do modelo.</param>
public record CreateFromTemplateRequest(string TemplateKey, string? Name = null);

/// <param name="Confirm">Confirmação explícita da exclusão (RN-A11).</param>
/// <param name="KeepHistory">
/// Manter o histórico de execuções e as tarefas geradas (a automação some das listagens, mas o histórico segue
/// consultável com o nome original), ou apagá-los junto. Sem resposta, a exclusão não acontece.
/// </param>
public record DeleteAutomationRequest(bool Confirm, bool? KeepHistory);
