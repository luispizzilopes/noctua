using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Format;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;

namespace ExtendFile.Noctua.Application.Modules.Portability.Services;

/// <summary>
/// Lê o arquivo de importação: confere tamanho e JSON, recusa versões de formato mais novas que a da instância
/// (RN-A16), migra as anteriores para a versão atual e desserializa. Não grava nada.
/// </summary>
public static class PortabilityReader
{
    /// <summary>Um migrador por versão de origem: transforma o JSON da versão N na versão N+1.</summary>
    private static readonly IReadOnlyDictionary<int, Func<JsonObject, JsonObject>> Migrations = new Dictionary<int, Func<JsonObject, JsonObject>>
    {
        // v1 → v2: o formato só ganhou a pasta da automação (opcional); nada a converter. O arquivo segue declarando a versão em que foi gerado.
        [1] = root => root,

        // v2 → v3: o formato só ganhou a requisição da etapa HTTP (definition.steps[].http); nada a converter.
        [2] = root => root,

        // v3 → v4: o formato só ganhou a definição da etapa de polling (definition.steps[].polling); nada a converter.
        [3] = root => root,

        // v4 → v5: o formato só ganhou a definição da etapa de callback (definition.steps[].callback); nada a converter.
        [4] = root => root
    };

    /// <summary>Caminho do primeiro <c>null</c> dentro de uma lista do arquivo, se houver (itens vazios não fazem sentido em nenhuma lista).</summary>
    private static string? FindNullItem(JsonNode? node, string path)
    {
        switch (node)
        {
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is null)
                        return $"{path}[{i}]";
                    if (FindNullItem(array[i], $"{path}[{i}]") is { } nested)
                        return nested;
                }

                return null;
            case JsonObject obj:
                foreach (var (name, child) in obj)
                {
                    if (FindNullItem(child, $"{path}.{name}") is { } nested)
                        return nested;
                }

                return null;
            default:
                return null;
        }
    }

    public static string HashOf(byte[] content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    public static ErrorOr<PortabilityFile> Read(byte[] content)
    {
        if (content.Length == 0)
            return Error.Validation("file", "O arquivo está vazio.");
        if (content.Length > PortabilityFormat.MaxFileBytes)
            return Error.Validation("file", $"O arquivo passa do tamanho máximo de {PortabilityFormat.MaxFileBytes / (1024 * 1024)} MB.");

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(content, nodeOptions: null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
        }
        catch (JsonException)
        {
            return Error.Validation("file", "O arquivo não é um JSON válido.");
        }

        if (node is not JsonObject root)
            return Error.Validation("file", "O arquivo não tem o formato de um pacote do Noctua (esperado um objeto JSON).");

        if (root["formatVersion"] is not JsonValue versionNode || !versionNode.TryGetValue<int>(out var version))
            return Error.Validation("formatVersion", "O arquivo não informa a versão do formato (formatVersion).");

        if (version > PortabilityFormat.CurrentVersion)
            return Error.Validation("formatVersion",
                $"O arquivo usa a versão {version} do formato, mais nova que a {PortabilityFormat.CurrentVersion} que esta instância entende. Atualize o Noctua para importá-lo.");
        if (version < PortabilityFormat.MinimumVersion)
            return Error.Validation("formatVersion", $"A versão {version} do formato não é mais suportada.");

        if (FindNullItem(root, "$") is { } nullPath)
            return Error.Validation("file", $"O arquivo tem um item vazio (null) em {nullPath}.");

        for (var from = version; from < PortabilityFormat.CurrentVersion; from++)
            root = Migrations[from](root);

        try
        {
            var file = root.Deserialize<PortabilityFile>(AutomationJson.Options);
            return file is null ? Error.Validation("file", "O arquivo está vazio.") : file;
        }
        catch (JsonException exception)
        {
            return Error.Validation("file", $"O arquivo está malformado: {exception.Message}");
        }
    }
}
