namespace ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

/// <summary>O que fazer quando o repositório tem alterações locais não salvas (RN-P07).</summary>
public enum LocalChangesPolicy
{
    /// <summary>Trabalhar numa cópia isolada, sem tocar nas alterações do usuário (padrão).</summary>
    IsolatedCopy = 1,

    /// <summary>Falhar a etapa com aviso.</summary>
    Fail = 2
}
