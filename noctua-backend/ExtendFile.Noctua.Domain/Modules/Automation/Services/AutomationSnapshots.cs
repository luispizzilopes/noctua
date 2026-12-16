using System.Text.Json;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>
/// Snapshot de uma versão (RN-A08): <c>{ "snapshotSchema": 1, "automation": { ... } }</c>. O número do schema permite
/// migrar snapshots antigos na leitura quando o modelo evoluir; versões novas que esta instância não conhece são recusadas.
/// </summary>
public static class AutomationSnapshots
{
    public const int CurrentSchema = 1;

    private sealed record Envelope(int SnapshotSchema, AutomationDocument Automation);

    public static string Serialize(AutomationDocument document)
        => JsonSerializer.Serialize(new Envelope(CurrentSchema, Normalize(document)), AutomationJson.Options);

    public static ErrorOr<AutomationDocument> Deserialize(string json)
    {
        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(json, AutomationJson.Options);
            if (envelope?.Automation is null || envelope.SnapshotSchema is < 1 or > CurrentSchema)
                return AutomationErrors.SnapshotInvalid;

            // Aqui entram os migradores de schema 1 → CurrentSchema, quando existirem.
            return envelope.Automation;
        }
        catch (JsonException)
        {
            return AutomationErrors.SnapshotInvalid;
        }
    }

    /// <summary>Lê um modelo pronto (embutido no assembly) no mesmo formato do snapshot.</summary>
    public static ErrorOr<AutomationDocument> DeserializeDocument(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<AutomationDocument>(json, AutomationJson.Options) ?? (ErrorOr<AutomationDocument>)AutomationErrors.SnapshotInvalid;
        }
        catch (JsonException)
        {
            return AutomationErrors.SnapshotInvalid;
        }
    }

    // A confirmação do modo "sem restrições" é só da requisição de edição; nunca entra na versão.
    private static AutomationDocument Normalize(AutomationDocument document)
        => document with
        {
            Steps = document.Steps?.Select(s => s with { UnrestrictedConfirmation = null }).ToList()
        };
}
