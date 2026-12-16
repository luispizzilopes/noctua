using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Opções de JSON da definição de automação: snapshots das versões, modelos prontos e colunas JSON do banco.</summary>
public static class AutomationJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}
