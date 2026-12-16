using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public class ClaudeCommandBuilderTests
{
    private const string Work = "/trabalho/kerdos";

    private static ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects.ClaudeInvocation Base()
        => ClaudeTestKit.Invocation(Work);

    private static IReadOnlyList<string> Args(ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects.ClaudeInvocation invocation)
    {
        var command = ClaudeCommandBuilder.Build(invocation);
        Assert.False(command.IsError, string.Join("; ", command.ErrorsOrEmptyList.Select(e => e.Description)));
        return command.Value.Arguments;
    }

    [Fact]
    public void Always_runs_non_interactively_with_a_streaming_json_output()
    {
        var args = Args(Base());

        Assert.Equal(["-p", "--output-format", "stream-json", "--verbose"], args.Take(4));
    }

    [Fact]
    public void The_scenario_from_the_spec_model_turns_and_tools_become_the_matching_arguments()
    {
        var args = Args(Base() with
        {
            Model = "sonnet", MaxTurns = 20, AllowedTools = ["Read", "WebSearch"]
        });

        Assert.Equal("sonnet", args[args.ToList().IndexOf("--model") + 1]);
        Assert.Equal("20", args[args.ToList().IndexOf("--max-turns") + 1]);
        var tools = args.ToList().IndexOf("--allowedTools");
        Assert.Equal(["Read", "WebSearch"], args.Skip(tools + 1).Take(2));
    }

    [Fact]
    public void No_credential_and_no_skip_permissions_flag_are_ever_added_by_default()
    {
        var args = Args(Base() with { Model = "opus", AllowedTools = ["Read"], DisallowedTools = ["Bash"] });

        Assert.DoesNotContain("--dangerously-skip-permissions", args);
        Assert.DoesNotContain(args, a => a.Contains("api-key", StringComparison.OrdinalIgnoreCase) || a.Contains("ANTHROPIC"));
    }

    [Theory]
    [InlineData(ClaudePermissionMode.Default, false)]
    [InlineData(ClaudePermissionMode.AcceptEdits, true)]
    public void Accept_edits_is_passed_only_when_asked_and_default_adds_nothing(ClaudePermissionMode mode, bool expected)
    {
        var args = Args(Base() with { PermissionMode = mode });

        Assert.Equal(expected, args.Contains("--permission-mode"));
        if (expected)
            Assert.Equal("acceptEdits", args[args.ToList().IndexOf("--permission-mode") + 1]);
    }

    [Fact]
    public void Unrestricted_mode_is_the_only_way_to_get_the_skip_permissions_flag()
    {
        var restricted = Args(Base());
        var unrestricted = Args(Base() with { Unrestricted = true });

        Assert.DoesNotContain("--dangerously-skip-permissions", restricted);
        Assert.Contains("--dangerously-skip-permissions", unrestricted);
        Assert.DoesNotContain("--strict-mcp-config", unrestricted);   // sem restrições: nada de bloquear integrações
    }

    [Fact]
    public void With_no_integration_allowed_no_mcp_server_is_loaded_strict_mode_with_an_empty_config()
    {
        var args = Args(Base());

        var config = args.ToList().IndexOf("--mcp-config");
        Assert.True(config >= 0);
        Assert.Equal("{\"mcpServers\":{}}", args[config + 1]);
        Assert.Contains("--strict-mcp-config", args);
    }

    [Fact]
    public void Allowed_integrations_become_server_level_rules_and_strict_mode_is_dropped()
    {
        var args = Args(Base() with { AllowedTools = ["Read"], AllowedMcpServers = ["google-sheets", "kerdos"] });

        var tools = args.ToList().IndexOf("--allowedTools");
        Assert.Equal(["Read", "mcp__google-sheets", "mcp__kerdos"], args.Skip(tools + 1).Take(3));
        Assert.DoesNotContain("--strict-mcp-config", args);
        Assert.DoesNotContain("--mcp-config", args);
    }

    [Theory]
    [InlineData(ClaudeEffort.Low, "low")]
    [InlineData(ClaudeEffort.Medium, "medium")]
    [InlineData(ClaudeEffort.High, "high")]
    [InlineData(ClaudeEffort.XHigh, "xhigh")]
    [InlineData(ClaudeEffort.Max, "max")]
    public void Effort_levels_map_to_the_cli_names(ClaudeEffort effort, string expected)
    {
        var args = Args(Base() with { Effort = effort });

        Assert.Equal(expected, args[args.ToList().IndexOf("--effort") + 1]);
    }

    [Fact]
    public void Disallowed_tools_and_duplicates_are_handled()
    {
        var args = Args(Base() with { AllowedTools = ["Read", "Read"], DisallowedTools = ["Bash(rm:*)", "Bash(rm:*)", "WebFetch"] });

        var allowed = args.ToList().IndexOf("--allowedTools");
        Assert.Equal("Read", args[allowed + 1]);
        Assert.Equal("--disallowedTools", args[allowed + 2]);
        var disallowed = args.ToList().IndexOf("--disallowedTools");
        Assert.Equal(["Bash(rm:*)", "WebFetch"], args.Skip(disallowed + 1).Take(2));
    }

    [Fact]
    public void A_tool_rule_with_spaces_stays_one_argument()
    {
        var args = Args(Base() with { AllowedTools = ["Bash(git commit -m \"a b\":*)"] });

        Assert.Contains("Bash(git commit -m \"a b\":*)", args);
    }

    [Fact]
    public void The_system_prompt_addition_is_one_self_contained_argument()
    {
        var args = Args(Base() with { AppendSystemPrompt = "-- termine com o bloco\nnoctua-result" });

        Assert.Contains("--append-system-prompt=-- termine com o bloco\nnoctua-result", args);
    }

    [Fact]
    public void The_instruction_goes_through_stdin_never_through_arguments()
    {
        var instruction = "Use o token SEGREDO-RESOLVIDO-123 e escreva o relatório.";

        var command = ClaudeCommandBuilder.Build(Base() with { Instruction = instruction }).Value;

        Assert.Equal(instruction, command.StandardInput);
        Assert.DoesNotContain(command.Arguments, a => a.Contains("SEGREDO-RESOLVIDO-123"));
    }

    [Fact]
    public void A_huge_instruction_still_goes_through_stdin()
    {
        var instruction = new string('x', 5 * 1024 * 1024);

        var command = ClaudeCommandBuilder.Build(Base() with { Instruction = instruction }).Value;

        Assert.Equal(instruction.Length, command.StandardInput.Length);
        Assert.All(command.Arguments, a => Assert.True(a.Length < 1000));
    }

    // ---------- validação: nada de automação vira opção do CLI

    [Theory]
    [InlineData("--dangerously-skip-permissions")]
    [InlineData("-p")]
    [InlineData("opus --dangerously-skip-permissions")]
    [InlineData("opus;rm -rf /")]
    [InlineData("a b")]
    [InlineData("")]
    [InlineData("opus\n--dangerously-skip-permissions")]
    public void A_model_that_could_become_an_option_is_refused(string model)
    {
        var result = ClaudeCommandBuilder.Build(Base() with { Model = model });

        Assert.Equal("Claude.Invocation.Model", Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData("sonnet")]
    [InlineData("claude-opus-5-5")]
    [InlineData("claude-haiku-4-5-20251001")]
    [InlineData("claude-sonnet-5-5[1m]")]
    [InlineData("us.anthropic.claude-sonnet-4-5:0")]
    public void Real_model_identifiers_are_accepted(string model)
    {
        Assert.False(ClaudeCommandBuilder.Build(Base() with { Model = model }).IsError);
    }

    [Theory]
    [InlineData("--dangerously-skip-permissions")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Bash\nRead")]
    public void A_tool_rule_that_could_become_an_option_or_break_the_line_is_refused(string tool)
    {
        var allowed = ClaudeCommandBuilder.Build(Base() with { AllowedTools = [tool] });
        var disallowed = ClaudeCommandBuilder.Build(Base() with { DisallowedTools = [tool] });

        Assert.True(allowed.IsError);
        Assert.True(disallowed.IsError);
    }

    [Theory]
    [InlineData("meu servidor")]
    [InlineData("-x")]
    [InlineData("a__b c")]
    [InlineData("")]
    public void An_invalid_integration_name_is_refused(string server)
    {
        var result = ClaudeCommandBuilder.Build(Base() with { AllowedMcpServers = [server] });

        Assert.Equal("Claude.Invocation.AllowedMcpServers", Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(1001)]
    public void Turn_limit_outside_the_range_is_refused(int turns)
    {
        Assert.Equal("Claude.Invocation.MaxTurns",
            Assert.Single(ClaudeCommandBuilder.Build(Base() with { MaxTurns = turns }).Errors).Code);
    }

    [Fact]
    public void Missing_basics_are_all_reported_together()
    {
        var result = ClaudeCommandBuilder.Build(Base() with
        {
            WorkingDirectory = "relativo", Instruction = "  ", Timeout = TimeSpan.Zero, Model = "--x"
        });

        Assert.Equal(4, result.Errors.Count);
        Assert.All(result.Errors, e => Assert.StartsWith("Claude.Invocation.", e.Code));
    }

    [Fact]
    public void Every_combination_without_unrestricted_omits_the_skip_permissions_flag()
    {
        var modes = new[] { ClaudePermissionMode.Default, ClaudePermissionMode.AcceptEdits };
        foreach (var mode in modes)
        foreach (var integrations in new[] { Array.Empty<string>(), new[] { "kerdos" } })
        foreach (var effort in new ClaudeEffort?[] { null, ClaudeEffort.Max })
        {
            var args = Args(Base() with { PermissionMode = mode, AllowedMcpServers = integrations, Effort = effort, Model = "opus" });
            Assert.DoesNotContain("--dangerously-skip-permissions", args);
        }
    }
}
