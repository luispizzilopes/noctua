using ExtendFile.Noctua.Infrastructure.Services.Notifications;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Detecção do serviço do sistema com HOME falso e arquivos falsos (RN-L07).</summary>
public class ServiceRegistrationDetectorTests : IDisposable
{
    private readonly TempDirectory _home = new();

    public void Dispose() => _home.Dispose();

    private static CommandProbe Probe(int exit, string output) => (_, _, _) => Task.FromResult((exit, output));

    private ServiceRegistrationDetector Detector(string platform, CommandProbe? probe = null) => new(_home.Path, platform, probe);

    private static void Touch(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
    }

    [Fact]
    public async Task Macos_is_registered_only_when_the_launch_agent_file_exists()
    {
        var detector = Detector("macos");
        Assert.False((await detector.DetectAsync()).Registered);

        Touch(detector.LaunchAgentFile);

        var registered = await detector.DetectAsync();
        Assert.True(registered.Registered);
        Assert.Equal("launchd", registered.Mechanism);
    }

    [Fact]
    public async Task Linux_needs_the_unit_file_and_it_must_be_enabled()
    {
        Assert.False((await Detector("linux", Probe(0, "enabled")).DetectAsync()).Registered);

        var detector = Detector("linux", Probe(1, "disabled\n"));
        Touch(detector.SystemdUnitFile);
        Assert.False((await detector.DetectAsync()).Registered);
        Assert.True((await Detector("linux", Probe(0, "enabled\n")).DetectAsync()).Registered);
    }

    [Fact]
    public async Task Other_systems_are_never_registered()
        => Assert.Null((await Detector("other").DetectAsync()).Mechanism);
}
