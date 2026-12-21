namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <param name="Id">Identificador da ferramenta no catálogo.</param>
/// <param name="Commands">Comandos de versão a tentar, em ordem (ex.: <c>python3 --version</c>, depois <c>py -3 --version</c>); vale o primeiro que responder.</param>
public record ToolProbeSpec(string Id, IReadOnlyList<IReadOnlyList<string>> Commands);

/// <param name="Binary">O programa que respondeu (primeiro item do comando); nulo se nenhum respondeu.</param>
/// <param name="Version">O número de versão lido da resposta; nulo se a ferramenta não está instalada.</param>
public record ToolProbeResult(string Id, string? Binary, string? Version)
{
    public bool Installed => Version is not null;
}

public interface IToolProbe
{
    /// <summary>Pergunta a versão de cada ferramenta à própria máquina, em paralelo. Nunca falha: ferramenta ausente volta como não instalada.</summary>
    Task<IReadOnlyList<ToolProbeResult>> ProbeAsync(IReadOnlyList<ToolProbeSpec> specs, CancellationToken cancellationToken = default);
}
