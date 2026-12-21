using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstalledTools;

/// <summary>
/// O que há instalado na máquina entre as ferramentas do <see cref="ToolCatalog"/>, com os comandos que a pessoa
/// pode liberar nas permissões de uma etapa. Só leitura: nada é gravado nem instalado.
/// </summary>
public class GetInstalledToolsUseCase : IUseCase
{
    private readonly IToolProbe _probe;
    private readonly IClock _clock;

    public GetInstalledToolsUseCase(IToolProbe probe, IClock clock)
    {
        _probe = probe;
        _clock = clock;
    }

    public async Task<ErrorOr<InstalledToolsResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var specs = ToolCatalog.All
            .Select(tool => new ToolProbeSpec(tool.Id, tool.Commands.Select(c => (IReadOnlyList<string>)c).ToList()))
            .ToList();
        var results = (await _probe.ProbeAsync(specs, cancellationToken)).ToDictionary(r => r.Id);

        var tools = ToolCatalog.All.Select(tool =>
        {
            var found = results.GetValueOrDefault(tool.Id);
            var suggestions = found?.Binary is { } binary
                ? tool.Suggestions.Select(s => s.Replace("{bin}", binary)).ToList()
                : [];
            return new InstalledToolResponse(
                tool.Id, tool.Name, tool.Category, tool.Description, tool.Required,
                found?.Installed ?? false, found?.Version, suggestions);
        }).ToList();

        return new InstalledToolsResponse(tools, _clock.UtcNow);
    }
}
