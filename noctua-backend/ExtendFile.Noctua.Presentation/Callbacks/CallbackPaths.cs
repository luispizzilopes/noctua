namespace ExtendFile.Noctua.Presentation.Callbacks;

/// <summary>O caminho do callback leva o token; nada que vá para log, erro ou tela pode mostrá-lo (RN-H44).</summary>
public static class CallbackPaths
{
    public const string Prefix = "/api/v1/callbacks/";
    public const string Masked = "/api/v1/callbacks/••••";

    /// <summary>O caminho com o token trocado por <c>••••</c>; qualquer outro caminho volta como está.</summary>
    public static string Mask(string? path)
        => path is not null && path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ? Masked : path ?? string.Empty;
}
