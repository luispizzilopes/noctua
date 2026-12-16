namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;

/// <param name="Models">Apelidos aceitos pela versão instalada do Claude Code; vazio se não foi possível ler (RN-M03).</param>
public record SuggestedModelsResponse(IReadOnlyList<string> Models);
