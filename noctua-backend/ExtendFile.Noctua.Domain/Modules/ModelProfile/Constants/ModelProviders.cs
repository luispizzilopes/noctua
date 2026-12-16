namespace ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;

/// <summary>Provedores de modelo. Só a Anthropic na versão inicial, mas o perfil já guarda o campo (RN-M08).</summary>
public static class ModelProviders
{
    public const string Anthropic = "anthropic";
    public const int MaxLength = 30;

    public static bool IsSupported(string? provider)
        => string.Equals(provider, Anthropic, StringComparison.OrdinalIgnoreCase);
}
