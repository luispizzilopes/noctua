using System.Text.Encodings.Web;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Secrets;

/// <summary>
/// Troca cada valor de segredo por <see cref="ISecretMasker.Replacement"/>. Valores curtos também
/// são mascarados (uma senha de 3 caracteres vazaria do mesmo jeito). Além do valor cru, mascara a
/// forma escapada para JSON, porque os logs são JSONL e o Claude pode devolver o valor entre aspas.
/// </summary>
public sealed class SecretMasker : ISecretMasker
{
    private static readonly JsonSerializerOptions StrictJson = new() { Encoder = JavaScriptEncoder.Default };
    private static readonly JsonSerializerOptions RelaxedJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // Do maior para o menor: um valor que contém outro tem de ser trocado inteiro antes.
    private readonly HashSet<string> _values = new(StringComparer.Ordinal);
    private volatile string[] _needles;

    public SecretMasker(IEnumerable<string> values)
    {
        foreach (var value in values.Where(v => !string.IsNullOrEmpty(v)))
            _values.Add(value);

        _needles = Build(_values);
    }

    /// <summary>Acrescenta um valor que só passa a existir durante a execução, como o token de callback (RN-H44).</summary>
    public void Register(string value)
    {
        if (string.IsNullOrEmpty(value))
            return;

        lock (_values)
        {
            if (_values.Add(value))
                _needles = Build(_values);
        }
    }

    private static string[] Build(IEnumerable<string> values)
    {
        var needles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            needles.Add(value);
            needles.Add(JsonEscaped(value, StrictJson));
            needles.Add(JsonEscaped(value, RelaxedJson));
        }

        return needles
            .OrderByDescending(n => n.Length)
            .ThenBy(n => n, StringComparer.Ordinal)
            .ToArray();
    }

    public string Mask(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? string.Empty;

        foreach (var needle in _needles)
            text = text.Replace(needle, ISecretMasker.Replacement, StringComparison.Ordinal);

        return text;
    }

    /// <summary>Conteúdo da string como o JSON a escreveria, sem as aspas das pontas.</summary>
    private static string JsonEscaped(string value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(value, options)[1..^1];
}
