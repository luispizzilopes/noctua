namespace ExtendFile.Noctua.Domain.Modules.Claude.Enums;

/// <summary>Como o Claude Code se autentica nesta instância (RN-M07). Deduzido só do ambiente.</summary>
public enum ClaudeAccessMode
{
    /// <summary>Conta do Claude Code: o login que o usuário fez no próprio CLI.</summary>
    Account = 1,

    /// <summary>Chave de API: <c>ANTHROPIC_API_KEY</c> presente no ambiente.</summary>
    ApiKey = 2
}
