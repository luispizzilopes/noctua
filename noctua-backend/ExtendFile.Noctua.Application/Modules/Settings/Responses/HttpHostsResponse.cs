namespace ExtendFile.Noctua.Application.Modules.Settings.Responses;

/// <summary>Allowlist de destinos das etapas HTTP (RN-H11): "host" ou "host:porta".</summary>
public record HttpHostsResponse(IReadOnlyList<string> Hosts);
