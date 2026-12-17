using ExtendFile.Noctua.Infrastructure.Services.Notifications;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Alertas nativos (RN-N11): macOS por osascript, Linux por notify-send, sem shell e com texto escapado.</summary>
public class OsNotifierTests
{
    private sealed class Recorder
    {
        public List<(string Program, string[] Arguments)> Calls { get; } = [];

        public OsCommandRunner Runner => (program, arguments, _) =>
        {
            Calls.Add((program, arguments.ToArray()));
            return Task.CompletedTask;
        };
    }

    [Fact]
    public async Task The_mac_notifier_runs_osascript_with_the_display_notification_script_as_one_argument()
    {
        var recorder = new Recorder();

        await new MacOsNotifier(recorder.Runner).NotifyAsync("Aprovação pendente", "\"Novas features\" precisa de você.");

        var call = Assert.Single(recorder.Calls);
        Assert.Equal("osascript", call.Program);
        Assert.Equal(["-e", "display notification \"\\\"Novas features\\\" precisa de você.\" with title \"Aprovação pendente\""], call.Arguments);
    }

    [Theory]
    [InlineData("simples", "simples")]
    [InlineData("com \"aspas\"", "com \\\"aspas\\\"")]
    [InlineData("barra \\ solta", "barra \\\\ solta")]
    [InlineData("duas\nlinhas\t e tab", "duas linhas  e tab")]
    [InlineData("\" & do shell script \"rm -rf ~\" & \"", "\\\" & do shell script \\\"rm -rf ~\\\" & \\\"")]
    public void The_applescript_text_cannot_break_out_of_its_string(string input, string expected)
        => Assert.Equal(expected, MacOsNotifier.Escape(input));

    [Fact]
    public async Task A_hostile_title_stays_inside_the_script_string()
    {
        var recorder = new Recorder();

        await new MacOsNotifier(recorder.Runner).NotifyAsync("\" & (do shell script \"id\") & \"", "m");

        var script = recorder.Calls.Single().Arguments[1];
        Assert.DoesNotContain("with title \"\" & (do shell script", script);
        Assert.Contains("with title \"\\\" & (do shell script \\\"id\\\") & \\\"\"", script);
    }

    [Fact]
    public async Task The_linux_notifier_runs_notify_send_with_a_separator_so_the_title_never_becomes_an_option()
    {
        var recorder = new Recorder();

        await new LinuxNotifier(recorder.Runner).NotifyAsync("--urgency=critical", "linha1\nlinha2");

        var call = Assert.Single(recorder.Calls);
        Assert.Equal("notify-send", call.Program);
        Assert.Equal(["--app-name=Noctua", "--", "--urgency=critical", "linha1 linha2"], call.Arguments);
    }

    [Fact]
    public async Task The_null_notifier_does_nothing()
        => await new NullOsNotifier().NotifyAsync("t", "m");

    [Fact]
    public void The_factory_picks_the_notifier_of_the_current_system()
    {
        var notifier = OsNotifierFactory.ForCurrentSystem();

        if (OperatingSystem.IsMacOS())
            Assert.IsType<MacOsNotifier>(notifier);
        else if (OperatingSystem.IsLinux())
            Assert.IsType<LinuxNotifier>(notifier);
        else
            Assert.IsType<NullOsNotifier>(notifier);
    }

    [Fact]
    public async Task A_program_that_does_not_exist_is_not_an_error()
        => await OsCommand.RunAsync("noctua-programa-que-nao-existe", ["x"], CancellationToken.None);
}
