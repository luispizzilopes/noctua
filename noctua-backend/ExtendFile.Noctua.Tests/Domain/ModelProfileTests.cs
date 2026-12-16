using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Services;
using ExtendFile.Noctua.Tests.Support;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Tests.Domain;

public class ModelProfileTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;

    private static ModelProfileAggregate New(string name, string model, string? fallback = null)
        => ModelProfileAggregate.Create(name, null, model, null, null, fallback, Now).Value;

    [Fact]
    public void Valid_profile_is_created_with_trimmed_fields_and_both_dates_set()
    {
        var result = ModelProfileAggregate.Create("  Profundo  ", null, " opus ", ClaudeEffort.High, 60, " sonnet ", Now);

        Assert.False(result.IsError);
        var profile = result.Value;
        Assert.NotEqual(Guid.Empty, profile.Id);
        Assert.Equal("Profundo", profile.Name);
        Assert.Equal("anthropic", profile.Provider);
        Assert.Equal("opus", profile.Model);
        Assert.Equal(ClaudeEffort.High, profile.Effort);
        Assert.Equal(60, profile.MaxTurns);
        Assert.Equal("sonnet", profile.FallbackModel);
        Assert.Equal(Now, profile.CreatedAtUtc);
        Assert.Equal(Now, profile.UpdatedAtUtc);
    }

    [Fact]
    public void Omitted_turns_default_to_30_and_blank_fallback_and_effort_stay_empty()
    {
        var profile = ModelProfileAggregate.Create("Rápido", "", "haiku", null, null, "   ", Now).Value;

        Assert.Equal(30, profile.MaxTurns);
        Assert.Null(profile.Effort);
        Assert.Null(profile.FallbackModel);
        Assert.Equal("anthropic", profile.Provider);
    }

    [Fact]
    public void Fallback_equal_to_the_primary_model_is_rejected_ignoring_case()
    {
        var result = ModelProfileAggregate.Create("X", null, "opus", null, null, "OPUS", Now);

        Assert.Contains(ModelProfileErrors.FallbackSameAsModel, result.Errors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(201)]
    public void Turns_outside_1_to_200_are_rejected(int turns)
    {
        var result = ModelProfileAggregate.Create("X", null, "opus", null, turns, null, Now);

        Assert.Contains(ModelProfileErrors.MaxTurnsInvalid, result.Errors);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(200)]
    public void Turns_at_the_limits_are_accepted(int turns)
        => Assert.False(ModelProfileAggregate.Create("X", null, "opus", null, turns, null, Now).IsError);

    [Theory]
    [InlineData("openai")]
    [InlineData("google")]
    public void Provider_other_than_anthropic_is_rejected(string provider)
    {
        var result = ModelProfileAggregate.Create("X", provider, "opus", null, null, null, Now);

        Assert.Contains(ModelProfileErrors.ProviderNotSupported, result.Errors);
    }

    [Fact]
    public void Provider_anthropic_is_accepted_ignoring_case()
        => Assert.Equal("anthropic", ModelProfileAggregate.Create("X", "Anthropic", "opus", null, null, null, Now).Value.Provider);

    [Theory]
    [InlineData("")]
    [InlineData("--dangerously-skip-permissions")]
    [InlineData("opus sonnet")]
    public void Model_that_could_not_be_a_cli_argument_value_is_rejected(string model)
    {
        var result = ModelProfileAggregate.Create("X", null, model, null, null, null, Now);

        Assert.Contains(ModelProfileErrors.ModelInvalid, result.Errors);
    }

    [Theory]
    [InlineData(ClaudeEffort.XHigh)]
    [InlineData(ClaudeEffort.Max)]
    [InlineData((ClaudeEffort)99)]
    public void Effort_above_high_is_rejected(ClaudeEffort effort)
    {
        var result = ModelProfileAggregate.Create("X", null, "opus", effort, null, null, Now);

        Assert.Contains(ModelProfileErrors.EffortInvalid, result.Errors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_name_is_rejected(string name)
        => Assert.Contains(ModelProfileErrors.NameInvalid, ModelProfileAggregate.Create(name, null, "opus", null, null, null, Now).Errors);

    [Fact]
    public void Failed_update_changes_nothing()
    {
        var profile = New("Profundo", "opus", "sonnet");

        var result = profile.Update("Outro", null, "haiku", null, 500, null, Now.AddHours(1));

        Assert.True(result.IsError);
        Assert.Equal("Profundo", profile.Name);
        Assert.Equal("opus", profile.Model);
        Assert.Equal("sonnet", profile.FallbackModel);
        Assert.Equal(Now, profile.UpdatedAtUtc);
    }

    [Fact]
    public void Update_replaces_the_document_and_keeps_the_creation_date()
    {
        var profile = New("Profundo", "opus", "sonnet");
        var later = Now.AddHours(1);

        var result = profile.Update("Profundo 2", null, "sonnet", ClaudeEffort.Low, 10, null, later);

        Assert.False(result.IsError);
        Assert.Equal("Profundo 2", profile.Name);
        Assert.Equal("sonnet", profile.Model);
        Assert.Null(profile.FallbackModel);
        Assert.Equal(Now, profile.CreatedAtUtc);
        Assert.Equal(later, profile.UpdatedAtUtc);
    }
}

public class ModelProfileResolverTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;

    private static ModelProfileAggregate Profile(string name, string model, string? fallback = null)
        => ModelProfileAggregate.Create(name, null, model, null, null, fallback, Now).Value;

    private readonly ModelProfileAggregate _step = Profile("Etapa", "haiku");
    private readonly ModelProfileAggregate _automation = Profile("Automação", "opus", "sonnet");
    private readonly ModelProfileAggregate _default = Profile("Padrão", "sonnet");

    [Fact]
    public void Step_profile_wins_over_automation_and_default()
    {
        var resolved = ModelProfileResolver.Resolve(_step, _automation, _default).Value;

        Assert.Same(_step, resolved.Profile);
        Assert.Equal("haiku", resolved.Model);
        Assert.Null(resolved.Fallback);
        Assert.Null(resolved.Warning);
    }

    [Fact]
    public void Without_a_step_profile_the_automation_profile_is_used_with_its_fallback()
    {
        var resolved = ModelProfileResolver.Resolve(null, _automation, _default).Value;

        Assert.Same(_automation, resolved.Profile);
        Assert.Equal("opus", resolved.Model);
        Assert.Equal("sonnet", resolved.Fallback);
    }

    [Fact]
    public void Without_step_or_automation_profile_the_instance_default_is_used()
    {
        var resolved = ModelProfileResolver.Resolve(null, null, _default).Value;

        Assert.Same(_default, resolved.Profile);
        Assert.Equal("sonnet", resolved.Model);
    }

    [Fact]
    public void Nothing_defined_at_any_level_is_an_error()
    {
        var result = ModelProfileResolver.Resolve(null, null, null);

        Assert.Equal(ModelProfileErrors.NoDefault, result.FirstError);
    }

    [Fact]
    public void Missing_model_with_a_fallback_runs_on_the_fallback_and_warns()
    {
        var resolved = ModelProfileResolver.Resolve(null, _automation, _default, model => model != "opus").Value;

        Assert.Same(_automation, resolved.Profile);
        Assert.Equal("sonnet", resolved.Model);
        Assert.Null(resolved.Fallback);
        Assert.Equal(ModelProfileResolver.UnavailableModelWarning, resolved.Warning);
    }

    [Fact]
    public void Missing_model_without_a_fallback_runs_on_the_default_profiles_model_and_warns()
    {
        var withoutFallback = Profile("Profundo", "opus");

        var resolved = ModelProfileResolver.Resolve(withoutFallback, null, _default, model => model != "opus").Value;

        Assert.Same(withoutFallback, resolved.Profile);
        Assert.Equal("sonnet", resolved.Model);
        Assert.Equal(ModelProfileResolver.UnavailableModelWarning, resolved.Warning);
    }

    [Fact]
    public void Missing_model_whose_fallback_is_also_missing_uses_the_default_profiles_model()
    {
        var resolved = ModelProfileResolver.Resolve(null, _automation, _default, model => model == "sonnet" ? false : model != "opus").Value;

        Assert.Equal("sonnet", resolved.Model);
        Assert.Equal(ModelProfileResolver.UnavailableModelWarning, resolved.Warning);
    }

    [Fact]
    public void Missing_model_of_the_default_profile_itself_keeps_running_and_warns()
    {
        var resolved = ModelProfileResolver.Resolve(null, null, _default, _ => false).Value;

        Assert.Equal("sonnet", resolved.Model);
        Assert.Equal(ModelProfileResolver.UnavailableModelWarning, resolved.Warning);
    }
}
