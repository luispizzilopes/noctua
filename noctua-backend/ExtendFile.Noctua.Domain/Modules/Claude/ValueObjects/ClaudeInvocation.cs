using ExtendFile.Noctua.Domain.Modules.Claude.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

/// <summary>Tudo o que define uma execução do Claude Code por uma etapa.</summary>
public sealed record ClaudeInvocation
{
    /// <summary>Pasta onde o processo roda: o espaço de trabalho da etapa ou uma pasta temporária.</summary>
    public required string WorkingDirectory { get; init; }

    /// <summary>Instrução já renderizada (variáveis e segredos substituídos). Vai por stdin, nunca por argumento.</summary>
    public required string Instruction { get; init; }

    /// <summary>Tempo máximo da etapa (RN-E05). Estourado, o processo e seus filhos são encerrados.</summary>
    public required TimeSpan Timeout { get; init; }

    public string? Model { get; init; }
    public ClaudeEffort? Effort { get; init; }
    public int? MaxTurns { get; init; }

    /// <summary>Regras como <c>Read</c> ou <c>Bash(git status:*)</c>.</summary>
    public IReadOnlyList<string> AllowedTools { get; init; } = [];
    public IReadOnlyList<string> DisallowedTools { get; init; } = [];

    /// <summary>Integrações (MCP) liberadas, pelo nome do servidor. Vazio: nenhum servidor MCP é carregado.</summary>
    public IReadOnlyList<string> AllowedMcpServers { get; init; } = [];

    public ClaudePermissionMode PermissionMode { get; init; } = ClaudePermissionMode.Default;

    /// <summary>Modo "sem restrições" (RN-P04): ignora todas as permissões. Só com confirmação dupla do usuário.</summary>
    public bool Unrestricted { get; init; }

    /// <summary>Acrescentado ao prompt de sistema; é por onde se pede o formato de retorno (RN-S12).</summary>
    public string? AppendSystemPrompt { get; init; }

    /// <summary>Retoma uma conversa (<c>--resume</c>): usado para pedir ao Claude a correção do formato do retorno sem refazer o trabalho.</summary>
    public string? ResumeSessionId { get; init; }

    public Guid? RunId { get; init; }
}
