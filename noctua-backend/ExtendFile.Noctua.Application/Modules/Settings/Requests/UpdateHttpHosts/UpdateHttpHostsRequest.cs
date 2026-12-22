namespace ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateHttpHosts;

/// <summary>A lista completa: o que não for enviado deixa de ser permitido.</summary>
public record UpdateHttpHostsRequest(IReadOnlyList<string> Hosts);
