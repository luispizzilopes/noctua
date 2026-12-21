using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstalledTools;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Application.Instance;

/// <summary>Aba "Ferramentas instaladas": o que a máquina tem e os comandos sugeridos para as permissões.</summary>
public class GetInstalledToolsUseCaseTests
{
    private sealed class FakeProbe(params ToolProbeResult[] found) : IToolProbe
    {
        public Task<IReadOnlyList<ToolProbeResult>> ProbeAsync(IReadOnlyList<ToolProbeSpec> specs, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ToolProbeResult>>(specs
                .Select(s => found.FirstOrDefault(f => f.Id == s.Id) ?? new ToolProbeResult(s.Id, null, null))
                .ToList());
    }

    [Fact]
    public async Task Sugere_comandos_com_o_programa_que_existe_na_maquina()
    {
        var useCase = new GetInstalledToolsUseCase(new FakeProbe(new ToolProbeResult("python", "py", "3.12.1")), new FakeClock());

        var result = await useCase.ExecuteAsync();

        var python = result.Value.Tools.Single(t => t.Id == "python");
        Assert.True(python.Installed);
        Assert.Equal("3.12.1", python.Version);
        Assert.Contains("py", python.SuggestedCommands);
        Assert.Contains("py -m pip", python.SuggestedCommands);
    }

    [Fact]
    public async Task Ferramenta_ausente_vem_sem_versao_e_sem_sugestao()
    {
        var useCase = new GetInstalledToolsUseCase(new FakeProbe(), new FakeClock());

        var result = await useCase.ExecuteAsync();

        var node = result.Value.Tools.Single(t => t.Id == "node");
        Assert.False(node.Installed);
        Assert.Null(node.Version);
        Assert.Empty(node.SuggestedCommands);
        Assert.True(node.Required);
    }

    [Fact]
    public void Catalogo_nao_repete_ids()
        => Assert.Equal(ToolCatalog.All.Count, ToolCatalog.All.Select(t => t.Id).Distinct().Count());
}
