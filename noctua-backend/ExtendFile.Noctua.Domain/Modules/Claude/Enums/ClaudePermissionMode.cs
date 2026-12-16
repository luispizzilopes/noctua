namespace ExtendFile.Noctua.Domain.Modules.Claude.Enums;

/// <summary>
/// Modo de permissão da invocação. <see cref="Default"/> não passa nenhuma opção: sem alguém para
/// responder, o Claude Code nega o que não foi liberado, que é exatamente o que RN-P05 pede.
/// </summary>
public enum ClaudePermissionMode
{
    Default = 0,

    /// <summary>Aceita edições de arquivo sem perguntar (etapas com escrita liberada).</summary>
    AcceptEdits = 1
}
