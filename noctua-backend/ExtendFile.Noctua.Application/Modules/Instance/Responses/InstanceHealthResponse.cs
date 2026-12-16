namespace ExtendFile.Noctua.Application.Modules.Instance.Responses;

public record InstanceHealthResponse(string Status, string Version, DateTime ServerTimeUtc);
