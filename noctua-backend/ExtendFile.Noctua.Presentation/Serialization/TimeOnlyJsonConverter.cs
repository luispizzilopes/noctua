using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExtendFile.Noctua.Presentation.Serialization;

/// <summary>Horários do dia na API como "HH:mm" (aceita também "HH:mm:ss").</summary>
public class TimeOnlyJsonConverter : JsonConverter<TimeOnly>
{
    private const string Format = "HH':'mm";
    private static readonly string[] AcceptedFormats = ["HH':'mm", "HH':'mm':'ss"];

    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        if (TimeOnly.TryParseExact(text, AcceptedFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return time;

        throw new JsonException("Horário inválido: use o formato HH:mm.");
    }

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
}
