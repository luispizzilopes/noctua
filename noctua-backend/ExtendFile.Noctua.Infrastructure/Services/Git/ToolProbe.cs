using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Git;

/// <summary>Roda <c>&lt;programa&gt; --version</c> sem shell e com tempo limite; só lê, nada é instalado nem alterado.</summary>
public partial class ToolProbe : IToolProbe
{
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(8);

    [GeneratedRegex(@"\d+(?:\.\d+)+")]
    private static partial Regex VersionNumber();

    public async Task<IReadOnlyList<ToolProbeResult>> ProbeAsync(IReadOnlyList<ToolProbeSpec> specs, CancellationToken cancellationToken = default)
        => await Task.WhenAll(specs.Select(spec => ProbeOneAsync(spec, cancellationToken)));

    private static async Task<ToolProbeResult> ProbeOneAsync(ToolProbeSpec spec, CancellationToken cancellationToken)
    {
        var directory = Path.GetTempPath();
        foreach (var command in spec.Commands)
        {
            var result = await GitProcess.RunAsync(command[0], directory, command.Skip(1).ToList(), CommandTimeout, cancellationToken);
            if (result.IsError || !result.Value.Succeeded)
                continue;

            // Java e outros escrevem a versão no erro padrão.
            var match = VersionNumber().Match($"{result.Value.StandardOutput}\n{result.Value.StandardError}");
            if (match.Success)
                return new ToolProbeResult(spec.Id, command[0], match.Value);
        }

        return new ToolProbeResult(spec.Id, null, null);
    }
}
