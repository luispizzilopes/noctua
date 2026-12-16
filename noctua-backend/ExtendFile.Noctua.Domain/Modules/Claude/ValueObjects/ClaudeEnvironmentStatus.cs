using ExtendFile.Noctua.Domain.Modules.Claude.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

/// <param name="Ready">O Claude Code está instalado e pronto para executar (logado, ou chave de API presente).</param>
/// <param name="Message">Orientação em português quando algo falta (como instalar, como entrar).</param>
public sealed record ClaudeEnvironmentStatus(
    bool Installed,
    string? Version,
    ClaudeAccessMode AccessMode,
    bool Ready,
    string? Message);

/// <param name="Accepted">O modelo foi aceito pelo Claude Code.</param>
/// <param name="Message">Texto do próprio Claude Code quando o modelo é recusado.</param>
public sealed record ClaudeModelTestResult(bool Accepted, string? EffectiveModel, string Message);
