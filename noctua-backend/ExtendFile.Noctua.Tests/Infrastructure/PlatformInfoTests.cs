using ExtendFile.Noctua.Infrastructure.Services.Execution;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Git for Windows e caminhos longos (suporte ao Windows).</summary>
public class PlatformInfoTests
{
    private static ExecutableEnvironment Windows(params string[] files)
    {
        var existing = files.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new ExecutableEnvironment(
            true, Path.GetFullPath("bin"), ".EXE;.CMD", Path.GetFullPath("home"), null, ';',
            p => existing.Contains(Path.GetFullPath(p)), _ => null);
    }

    private static string Git => Path.Combine(Path.GetFullPath("bin"), "git.exe");

    [Fact]
    public async Task Outside_windows_there_is_nothing_to_warn_and_the_shell_is_available()
    {
        var check = await new PlatformInfo(isWindows: false).CheckAsync();

        Assert.Empty(check.Warnings);
        Assert.True(check.ShellAvailable);
        Assert.Null(check.ShellMessage);
    }

    [Fact]
    public async Task Windows_without_git_reports_it_and_blocks_the_shell()
    {
        var check = await new PlatformInfo("git", isWindows: true, Windows(), () => 1).CheckAsync();

        Assert.False(check.ShellAvailable);
        Assert.Equal(PlatformInfo.GitMissing, check.ShellMessage);
        Assert.Contains(PlatformInfo.GitMissing, check.Warnings);
    }

    [Fact]
    public async Task Windows_with_git_and_long_paths_has_no_warnings()
    {
        var check = await new PlatformInfo("git", isWindows: true, Windows(Git), () => 1).CheckAsync();

        Assert.True(check.ShellAvailable);
        Assert.Empty(check.Warnings);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(null)]
    public async Task Long_paths_off_is_only_a_warning(int? registryValue)
    {
        var check = await new PlatformInfo("git", isWindows: true, Windows(Git), () => registryValue).CheckAsync();

        Assert.True(check.ShellAvailable);
        Assert.Equal(new[] { PlatformInfo.LongPathsDisabled }, check.Warnings);
    }
}
