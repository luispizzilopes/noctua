using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Tests.Domain;

public class VariableTests
{
    [Theory]
    [InlineData("app")]
    [InlineData("repo_2")]
    public void Valid_names_are_accepted(string name)
        => Assert.False(Variable.Create(name, "Kerdos", null, "variables[0]").IsError);

    [Theory]
    [InlineData("")]
    [InlineData("App")]
    [InlineData("2app")]
    [InlineData("meu-app")]
    [InlineData("item")]
    [InlineData("segredos")]
    public void Invalid_or_reserved_names_are_rejected_with_the_field_path(string name)
    {
        var result = Variable.Create(name, null, null, "variables[3]");

        Assert.Equal("variables[3].name", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Description_and_value_are_trimmed_or_limited()
    {
        var created = Variable.Create("app", "x", "   ", "v").Value;
        var tooLong = Variable.Create("app", new string('a', Defaults.VariableValueMaxLength + 1), null, "v");

        Assert.Null(created.Description);
        Assert.Equal("v.defaultValue", Assert.Single(tooLong.Errors).Code);
    }
}

public class InstructionTests
{
    [Fact]
    public void Variables_exclude_system_markers_and_repeat_once()
    {
        var instruction = new Instruction("Pesquise {produto} e {produto} em {app}. {item} {etapas.pesquisa.resumo} {segredos.API_KEY} {data}");

        Assert.Equal(["produto", "app"], instruction.Variables());
    }

    [Fact]
    public void Step_references_come_with_their_field()
    {
        var references = new Instruction("Use {etapas.pesquisa.resumo} e {etapas.plano.nota} e {etapas.pesquisa.resumo}").StepReferences();

        Assert.Equal([new StepReference("pesquisa", "resumo"), new StepReference("plano", "nota")], references);
    }

    [Fact]
    public void Rewriting_keys_updates_only_the_renamed_references()
    {
        var result = Instruction.RewriteStepKeys("{etapas.pesquisa.resumo} e {etapas.plano.x} e {pesquisa}",
            new Dictionary<string, string> { ["pesquisa"] = "busca" });

        Assert.Equal("{etapas.busca.resumo} e {etapas.plano.x} e {pesquisa}", result);
    }

    [Fact]
    public void Item_and_emptiness_are_detected()
    {
        Assert.True(new Instruction("Para {item}").UsesItem);
        Assert.False(new Instruction("Sem item").UsesItem);
        Assert.True(new Instruction("  ").IsEmpty);
    }
}

public class PermissionSetTests
{
    [Fact]
    public void Everything_but_reading_is_blocked_by_default()
    {
        var blocked = PermissionSet.Blocked;

        Assert.True(blocked.ReadFiles);
        Assert.False(blocked.WriteFiles);
        Assert.False(blocked.DeleteFiles);
        Assert.False(blocked.WebAccess);
        Assert.False(blocked.CanRunCommands);
        Assert.Empty(blocked.AllowedMcpServers);
        Assert.False(blocked.PushCode);
    }

    [Fact]
    public void Lists_are_trimmed_and_deduplicated()
    {
        var result = PermissionSet.Create(false, false, true, ["a.com", " a.com ", ""], ["git", "git"], ["Google Sheets"], false, "p").Value;

        Assert.Equal(["a.com"], result.AllowedSites);
        Assert.Equal(["git"], result.AllowedCommands);
        Assert.True(result.CanRunCommands);
    }

    [Fact]
    public void Site_list_without_web_access_is_rejected()
        => Assert.Equal("p.allowedSites", Assert.Single(PermissionSet.Create(false, false, false, ["a.com"], null, null, false, "p").Errors).Code);
}

public class OutputSchemaTests
{
    [Fact]
    public void Numeric_field_with_range_is_kept_and_findable()
    {
        var schema = OutputSchema.Create([new ReturnField("relevancia", ReturnFieldType.Number, 0, 10)], "f").Value;

        Assert.Equal(10, schema.Find("relevancia")!.Max);
        Assert.Null(schema.Find("outro"));
    }

    [Fact]
    public void Problems_are_reported_per_field()
    {
        var result = OutputSchema.Create(
        [
            new ReturnField("Ruim", ReturnFieldType.Text),
            new ReturnField("resumo", ReturnFieldType.Text),
            new ReturnField("a", ReturnFieldType.Text), new ReturnField("a", ReturnFieldType.Text),
            new ReturnField("faixa", ReturnFieldType.Text, 0, 1),
            new ReturnField("invertida", ReturnFieldType.Number, 5, 1)
        ], "f");

        var codes = result.Errors.Select(e => e.Code).ToArray();
        Assert.Contains("f[0].name", codes);
        Assert.Contains("f[1].name", codes);
        Assert.Contains("f[3].name", codes);
        Assert.Contains("f[4].min", codes);
        Assert.Contains("f[5].min", codes);
    }
}

public class ConditionTests
{
    [Fact]
    public void Well_formed_conditions_have_no_problems()
    {
        Assert.Empty(Condition.OnStatus(StatusConditionValue.Success).Validate("c", true));
        Assert.Empty(Condition.OnField("relevancia", ConditionOperator.GreaterThanOrEqual, "7").Validate("c", true));
        Assert.Empty(Condition.Ask("Achou algo novo?").Validate("c", true));
        Assert.Empty(Condition.Otherwise.Validate("c", true));
    }

    [Fact]
    public void Missing_parts_and_a_misplaced_otherwise_are_problems()
    {
        Assert.NotEmpty(new Condition(ConditionKind.Status).Validate("c", true));
        Assert.NotEmpty(new Condition(ConditionKind.Field, Field: "x").Validate("c", true));
        Assert.NotEmpty(new Condition(ConditionKind.NaturalLanguage, Question: " ").Validate("c", true));
        Assert.NotEmpty(Condition.Otherwise.Validate("c", allowOtherwise: false));
        Assert.NotEmpty(new Condition((ConditionKind)99).Validate("c", true));
    }
}

public class LinkTimingTests
{
    [Fact]
    public void Nothing_informed_means_no_timing()
        => Assert.Null(LinkTiming.Create(null, "  ", "t").Value);

    [Fact]
    public void Delay_or_start_time_alone_are_accepted()
    {
        Assert.Equal(30, LinkTiming.Create(30, null, "t").Value!.DelayMinutes);
        Assert.Equal("02:00", LinkTiming.Create(null, " 02:00 ", "t").Value!.StartAt);
    }

    [Fact]
    public void Both_together_are_rejected()
        => Assert.Equal("t", Assert.Single(LinkTiming.Create(30, "02:00", "t").Errors).Code);

    [Theory]
    [InlineData(0, null)]
    [InlineData(null, "25:00")]
    [InlineData(null, "2h")]
    public void Out_of_range_values_are_rejected(int? delay, string? start)
        => Assert.True(LinkTiming.Create(delay, start, "t").IsError);
}

public class ActionTypeCatalogTests
{
    [Fact]
    public void There_are_exactly_the_seven_action_types()
        => Assert.Equal(Enum.GetValues<ActionType>().Order(), ActionTypeCatalog.All.Select(p => p.Type).Order());

    [Theory]
    [InlineData(ActionType.WebResearch, false, false, true, false, 30, false)]
    [InlineData(ActionType.DataCollection, true, false, true, false, 30, false)]
    [InlineData(ActionType.Files, true, false, false, false, 30, false)]
    [InlineData(ActionType.Code, true, false, false, true, 90, true)]
    [InlineData(ActionType.Planning, true, false, false, false, 30, false)]
    [InlineData(ActionType.Script, false, false, false, false, 30, false)]
    [InlineData(ActionType.Free, false, false, false, false, 30, false)]
    public void Defaults_table(ActionType type, bool write, bool delete, bool web, bool push, int minutes, bool repository)
    {
        var profile = ActionTypeCatalog.Get(type);

        Assert.Equal(write, profile.Permissions.WriteFiles);
        Assert.Equal(delete, profile.Permissions.DeleteFiles);
        Assert.Equal(web, profile.Permissions.WebAccess);
        Assert.Equal(push, profile.Permissions.PushCode);
        Assert.Equal(minutes, profile.MaxDurationMinutes);
        Assert.Equal(repository, profile.RequiresRepository);
    }

    [Fact]
    public void Code_allows_git_and_test_commands_and_returns_branch_pr_and_tests()
    {
        var code = ActionTypeCatalog.Get(ActionType.Code);

        Assert.Contains("git", code.Permissions.AllowedCommands);
        Assert.Contains("dotnet test", code.Permissions.AllowedCommands);
        Assert.Equal(["branch", "link_pr", "status_testes"], code.ReturnFields.Select(f => f.Name).ToArray());
    }

    [Fact]
    public void Delete_is_never_granted_by_default_and_script_runs_no_commands_until_listed()
    {
        Assert.All(ActionTypeCatalog.All, p => Assert.False(p.Permissions.DeleteFiles));
        Assert.False(ActionTypeCatalog.Get(ActionType.Script).Permissions.CanRunCommands);
    }

    [Fact]
    public void Default_return_fields_are_valid_and_never_collide_with_the_standard_return()
    {
        foreach (var profile in ActionTypeCatalog.All)
            Assert.False(OutputSchema.Create(profile.ReturnFields, "f").IsError, profile.Type.ToString());
    }
}

public class CronExpressionTests
{
    [Theory]
    [InlineData("* * * * *")]
    [InlineData("*/5 * * * *")]
    [InlineData("0 7 * * 1")]
    [InlineData("0 7 1-7 * MON")]
    [InlineData("0,30 8-18/2 * JAN,JUN *")]
    [InlineData("0 0 * * 7")]
    public void Valid_expressions(string expression) => Assert.True(CronExpression.IsValid(expression));

    [Theory]
    [InlineData("99 * * * *")]
    [InlineData("* * * *")]
    [InlineData("* * * * * *")]
    [InlineData("60 * * * *")]
    [InlineData("* 24 * * *")]
    [InlineData("* * 0 * *")]
    [InlineData("* * * 13 *")]
    [InlineData("* * * * 8")]
    [InlineData("5-1 * * * *")]
    [InlineData("*/0 * * * *")]
    [InlineData("a * * * *")]
    [InlineData("1,,2 * * * *")]
    [InlineData("")]
    [InlineData(null)]
    public void Invalid_expressions(string? expression) => Assert.False(CronExpression.IsValid(expression));
}
