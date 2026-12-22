using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

/// <summary>
/// O que o serviço mandou no callback (RN-H33, RN-H42): o corpo como texto, os cabeçalhos (os sensíveis já mascarados) e a query.
/// Vai em JSON na <c>CallbackWait</c> e some com o log (RN-E11).
/// </summary>
public sealed record CallbackPayload(
    string? Body,
    IReadOnlyDictionary<string, string> Headers,
    IReadOnlyDictionary<string, string> Query,
    DateTime ReceivedAtUtc,
    string? ContentType = null)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static CallbackPayload? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonSerializer.Deserialize<CallbackPayload>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// O que a etapa de callback precisa saber da espera ao rodar (RN-H31): a fase (inicial ainda não aceita ou já recebida), o que
/// chegou e como. <see cref="Accepted"/> falso = enviar a requisição inicial; verdadeiro = ler o que veio e concluir.
/// </summary>
public sealed record CallbackState(
    Guid WaitId,
    bool Accepted,
    ExtendFile.Noctua.Domain.Modules.Execution.Enums.CallbackStatus Status,
    DateTime ExpiresAtUtc,
    string? PayloadJson,
    bool ReceivedManually,
    string? ReceivedBy);
