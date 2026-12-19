using ExtendFile.Noctua.Infrastructure.Services.Git;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public class GitProcessOptionsTests
{
    [Theory]
    [InlineData("git")]
    [InlineData("git.exe")]
    [InlineData(@"C:\Program Files\Git\cmd\git.exe")]
    public void On_windows_git_gets_long_paths(string binary)
        => Assert.Equal(new[] { "-c", "core.longpaths=true", "status" }, GitProcess.WithPlatformOptions(binary, ["status"], isWindows: true));

    [Fact]
    public void The_gh_cli_never_gets_the_git_option()
        => Assert.Equal(new[] { "pr", "create" }, GitProcess.WithPlatformOptions("gh", ["pr", "create"], isWindows: true));

    [Fact]
    public void Outside_windows_the_arguments_are_untouched()
        => Assert.Equal(new[] { "status" }, GitProcess.WithPlatformOptions("git", ["status"], isWindows: false));
}
