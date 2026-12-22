using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.HttpStep.Requests;

/// <summary>
/// A requisição a testar e os dados de exemplo (RN-H14). Marcadores de etapas anteriores só resolvem com <paramref name="Steps"/>:
/// a prévia não lê execuções.
/// </summary>
/// <param name="Variables">Nome da variável → valor de exemplo.</param>
/// <param name="Steps">Chave da etapa → campos de retorno de exemplo (um objeto JSON), para <c>{etapas.chave.campo}</c>.</param>
/// <param name="Item">Valor de exemplo de <c>{item}</c>, se a etapa roda numa repetição.</param>
/// <param name="Confirmed">Obrigatória fora de GET: o usuário viu método e host antes de enviar.</param>
public record HttpStepPreviewRequest(
    StepHttp Http,
    IReadOnlyDictionary<string, string>? Variables = null,
    IReadOnlyDictionary<string, JsonElement>? Steps = null,
    string? Item = null,
    bool Confirmed = false);
