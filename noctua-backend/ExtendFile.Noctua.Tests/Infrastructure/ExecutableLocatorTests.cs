using ExtendFile.Noctua.Infrastructure.Services.Execution;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Localização de claude, git e gh, com um sistema de arquivos simulado (suporte ao Windows).</summary>
public class ExecutableLocatorTests
{
    private static ExecutableEnvironment Windows(
        IEnumerable<string> files, string path = "", string? pathExt = ".COM;.EXE;.BAT;.CMD", IDictionary<string, string>? texts = null, string home = "home")
    {
        var existing = files.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new ExecutableEnvironment(
            true, path, pathExt, Path.GetFullPath(home), Path.GetFullPath("appdata"), ';',
            p => existing.Contains(Path.GetFullPath(p)),
            p => texts is not null && texts.TryGetValue(Path.GetFullPath(p), out var text) ? text : null);
    }

    [Fact]
    public void Outside_windows_the_name_goes_as_it_came()
    {
        var env = Windows([]) with { IsWindows = false };

        var command = ExecutableLocator.Prepare("claude", ["-p", "oi"], env);

        Assert.Equal("claude", command.FileName);
        Assert.Equal(new[] { "-p", "oi" }, command.Arguments);
    }

    [Fact]
    public void An_exe_in_the_path_is_found()
    {
        var bin = Path.GetFullPath("bin");
        var env = Windows([Path.Combine(bin, "claude.exe")], path: bin);

        Assert.Equal(Path.Combine(bin, "claude.exe"), ExecutableLocator.Prepare("claude", [], env).FileName);
    }

    [Fact]
    public void Known_folders_are_searched_after_the_path()
    {
        var local = Path.Combine(Path.GetFullPath("home"), ".local", "bin", "claude.exe");
        var env = Windows([local], path: Path.GetFullPath("outra"));

        Assert.Equal(local, ExecutableLocator.Prepare("claude", [], env).FileName);
    }

    [Fact]
    public void A_missing_executable_keeps_the_name_so_the_failure_is_the_usual_one()
        => Assert.Equal("claude", ExecutableLocator.Prepare("claude", [], Windows([])).FileName);

    [Fact]
    public void An_npm_shim_is_unwrapped_to_node_and_the_script_never_goes_through_cmd()
    {
        var npm = Path.GetFullPath("npm");
        var shim = Path.Combine(npm, "claude.cmd");
        var script = Path.Combine(npm, "node_modules", "@anthropic-ai", "claude-code", "cli.js");
        var node = Path.Combine(npm, "node.exe");
        var texts = new Dictionary<string, string>
        {
            [shim] = "@ECHO off\r\n\"%~dp0\\node.exe\" \"%~dp0\\node_modules\\@anthropic-ai\\claude-code\\cli.js\" %*"
        };
        var env = Windows([shim, script, node], path: npm, texts: texts);

        var command = ExecutableLocator.Prepare("claude", ["--append-system-prompt", "texto com & % \" e\nquebra"], env);

        Assert.Equal(node, command.FileName);
        Assert.Equal(new[] { script, "--append-system-prompt", "texto com & % \" e\nquebra" }, command.Arguments);
    }

    [Fact]
    public void An_npm_shim_that_calls_an_exe_runs_the_exe()
    {
        var npm = Path.GetFullPath("npm");
        var shim = Path.Combine(npm, "claude.cmd");
        var exe = Path.Combine(npm, "node_modules", "claude-code", "bin", "claude.exe");
        var texts = new Dictionary<string, string> { [shim] = "\"%dp0%\\node_modules\\claude-code\\bin\\claude.exe\" %*" };
        var env = Windows([shim, exe], path: npm, texts: texts);

        Assert.Equal(exe, ExecutableLocator.Prepare("claude", ["--version"], env).FileName);
    }

    [Fact]
    public void A_shim_that_cannot_be_read_is_not_run_through_cmd()
    {
        var npm = Path.GetFullPath("npm");
        var shim = Path.Combine(npm, "claude.cmd");
        var env = Windows([shim], path: npm);

        // Fica o próprio atalho: o sistema recusa iniciá-lo sem shell e o usuário recebe a mensagem de CLI não encontrado.
        Assert.Equal(shim, ExecutableLocator.Prepare("claude", ["-p"], env).FileName);
    }

    [Fact]
    public void A_configured_full_path_is_used_first()
    {
        var exe = Path.Combine(Path.GetFullPath("meu"), "claude.exe");
        var env = Windows([exe], path: Path.GetFullPath("bin"));

        Assert.Equal(exe, ExecutableLocator.Prepare(exe, [], env).FileName);
    }
}
