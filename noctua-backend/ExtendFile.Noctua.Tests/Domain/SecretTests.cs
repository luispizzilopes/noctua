using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;
using ExtendFile.Noctua.Tests.Support;
using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Tests.Domain;

public class SecretTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;

    [Theory]
    [InlineData("SHEETS_TOKEN")]
    [InlineData("A")]
    [InlineData("GITHUB_TOKEN_2")]
    [InlineData("A1_B2")]
    public void Valid_names_are_accepted(string name)
    {
        Assert.True(SecretAggregate.IsValidName(name));
        Assert.False(SecretAggregate.Create(name, "cifrado", null, Now).IsError);
    }

    [Theory]
    [InlineData("meu token")]
    [InlineData("sheets_token")]
    [InlineData("Sheets_Token")]
    [InlineData("1TOKEN")]
    [InlineData("_TOKEN")]
    [InlineData("TOKEN-X")]
    [InlineData("TOKEN.X")]
    [InlineData("TOKEÑ")]
    [InlineData("TOKEN\n")]
    [InlineData("")]
    [InlineData(null)]
    public void Names_outside_the_format_are_refused(string? name)
    {
        Assert.False(SecretAggregate.IsValidName(name));

        var result = SecretAggregate.Create(name!, "cifrado", null, Now);

        Assert.Equal("Secret.Name", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Name_length_limit_is_64()
    {
        Assert.True(SecretAggregate.IsValidName(new string('A', 64)));
        Assert.False(SecretAggregate.IsValidName(new string('A', 65)));
    }

    [Fact]
    public void Created_secret_keeps_only_the_encrypted_value_and_both_dates()
    {
        var secret = SecretAggregate.Create("SHEETS_TOKEN", "payload-cifrado", "  Token da planilha  ", Now).Value;

        Assert.NotEqual(Guid.Empty, secret.Id);
        Assert.Equal("SHEETS_TOKEN", secret.Name);
        Assert.Equal("payload-cifrado", secret.EncryptedValue);
        Assert.Equal("Token da planilha", secret.Description);
        Assert.Equal(Now, secret.CreatedAtUtc);
        Assert.Equal(Now, secret.UpdatedAtUtc);
    }

    [Fact]
    public void Empty_encrypted_value_is_refused()
    {
        var result = SecretAggregate.Create("SHEETS_TOKEN", "", null, Now);

        Assert.Equal("Secret.Value", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Name_and_value_problems_are_reported_together()
    {
        var result = SecretAggregate.Create("meu token", "", new string('d', 501), Now);

        Assert.Equal(3, result.Errors.Count);
    }

    [Fact]
    public void Replacing_the_value_moves_only_the_updated_date()
    {
        var secret = SecretAggregate.Create("SHEETS_TOKEN", "antigo", null, Now).Value;
        var later = Now.AddMinutes(10);

        var result = secret.ReplaceValue("novo", later);

        Assert.False(result.IsError);
        Assert.Equal("novo", secret.EncryptedValue);
        Assert.Equal(Now, secret.CreatedAtUtc);
        Assert.Equal(later, secret.UpdatedAtUtc);
    }

    [Fact]
    public void Replacing_with_an_empty_value_is_refused_and_keeps_the_old_one()
    {
        var secret = SecretAggregate.Create("SHEETS_TOKEN", "antigo", null, Now).Value;

        var result = secret.ReplaceValue("", Now.AddDays(1));

        Assert.True(result.IsError);
        Assert.Equal("antigo", secret.EncryptedValue);
        Assert.Equal(Now, secret.UpdatedAtUtc);
    }

    [Fact]
    public void Description_can_be_changed_and_cleared()
    {
        var secret = SecretAggregate.Create("SHEETS_TOKEN", "x", "antiga", Now).Value;

        secret.ChangeDescription("nova", Now.AddMinutes(1));
        Assert.Equal("nova", secret.Description);

        secret.ChangeDescription("   ", Now.AddMinutes(2));
        Assert.Null(secret.Description);
        Assert.Equal("x", secret.EncryptedValue);
    }

    [Fact]
    public void Description_over_500_characters_is_refused()
    {
        var secret = SecretAggregate.Create("SHEETS_TOKEN", "x", "ok", Now).Value;

        var result = secret.ChangeDescription(new string('d', 501), Now);

        Assert.Equal("Secret.Description", Assert.Single(result.Errors).Code);
        Assert.Equal("ok", secret.Description);
    }
}

public class SecretReferencesTests
{
    [Fact]
    public void Extract_returns_each_referenced_name_once_in_order_of_appearance()
    {
        var names = SecretReferences.Extract(
            "Use {segredos.SHEETS_TOKEN} e depois {segredos.GITHUB_TOKEN}; de novo {segredos.SHEETS_TOKEN}.");

        Assert.Equal(["SHEETS_TOKEN", "GITHUB_TOKEN"], names);
    }

    [Theory]
    [InlineData("{segredos.sheets_token}")]
    [InlineData("{segredos.}")]
    [InlineData("{segredos.1ABC}")]
    [InlineData("{secrets.TOKEN}")]
    [InlineData("{ segredos.TOKEN }")]
    [InlineData("segredos.TOKEN")]
    [InlineData("{etapas.pesquisa.resumo}")]
    [InlineData("")]
    [InlineData(null)]
    public void Extract_ignores_text_that_is_not_a_secret_reference(string? text)
    {
        Assert.Empty(SecretReferences.Extract(text));
    }

    [Fact]
    public void Placeholder_round_trips_through_extract()
    {
        Assert.Equal(["MEU_TOKEN"], SecretReferences.Extract($"x {SecretReferences.Placeholder("MEU_TOKEN")} y"));
    }

    [Fact]
    public void Replace_substitutes_known_names_and_leaves_unknown_references_as_they_are()
    {
        var text = SecretReferences.Replace(
            "A={segredos.A} B={segredos.B} C={segredos.A}",
            new Dictionary<string, string> { ["A"] = "valor-a" });

        Assert.Equal("A=valor-a B={segredos.B} C=valor-a", text);
    }

    [Fact]
    public void Replace_does_not_reinterpret_values_that_look_like_references()
    {
        var text = SecretReferences.Replace(
            "{segredos.A} {segredos.B}",
            new Dictionary<string, string> { ["A"] = "{segredos.B}", ["B"] = "b" });

        Assert.Equal("{segredos.B} b", text);
    }
}
