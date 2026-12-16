using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Infrastructure.Services.Secrets;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public class SecretMaskerTests
{
    private const string Mask = ISecretMasker.Replacement;

    [Fact]
    public void Replacement_is_four_bullets()
    {
        Assert.Equal("••••", Mask);
    }

    [Fact]
    public void Several_secrets_are_masked_wherever_they_appear()
    {
        var masker = new SecretMasker(["token-da-planilha", "ghp_ABC123"]);

        var masked = masker.Mask("usei token-da-planilha e ghp_ABC123; de novo token-da-planilha");

        Assert.Equal($"usei {Mask} e {Mask}; de novo {Mask}", masked);
    }

    [Theory]
    [InlineData("a", "banana", $"b••••n••••n••••")]
    [InlineData("ab", "xaby", "x••••y")]
    [InlineData("123", "pin 123!", "pin ••••!")]
    public void Values_shorter_than_four_characters_are_masked_too(string secret, string text, string expected)
    {
        Assert.Equal(expected, new SecretMasker([secret]).Mask(text));
    }

    [Fact]
    public void A_secret_that_contains_another_is_masked_whole()
    {
        var masker = new SecretMasker(["abc", "abcdef"]);

        Assert.Equal($"{Mask} {Mask}", masker.Mask("abcdef abc"));
    }

    [Fact]
    public void Order_of_the_secrets_does_not_change_the_result()
    {
        var forward = new SecretMasker(["abc", "abcdef"]).Mask("x abcdef y");
        var backward = new SecretMasker(["abcdef", "abc"]).Mask("x abcdef y");

        Assert.Equal(forward, backward);
        Assert.Equal($"x {Mask} y", forward);
    }

    [Fact]
    public void Json_escaped_form_is_masked_as_well()
    {
        var masker = new SecretMasker(["a\"b\\c"]);

        Assert.Equal($"{{\"k\":\"{Mask}\"}}", masker.Mask("{\"k\":\"a\\\"b\\\\c\"}"));
        Assert.Equal($"cru: {Mask}", masker.Mask("cru: a\"b\\c"));
    }

    [Fact]
    public void Non_ascii_values_are_masked_raw_and_with_unicode_escapes()
    {
        var masker = new SecretMasker(["açúcar"]);

        Assert.Equal($"{Mask} e {Mask}", masker.Mask("açúcar e a\\u00E7\\u00FAcar"));
    }

    [Fact]
    public void Multi_line_secrets_are_masked_including_their_escaped_newlines()
    {
        var masker = new SecretMasker(["linha1\nlinha2"]);

        Assert.Equal($"{Mask} / {Mask}", masker.Mask("linha1\nlinha2 / linha1\\nlinha2"));
    }

    [Fact]
    public void Matching_is_exact_and_case_sensitive()
    {
        var masker = new SecretMasker(["Token-Secreto"]);

        Assert.Equal("token-secreto", masker.Mask("token-secreto"));
        Assert.Equal(Mask, masker.Mask("Token-Secreto"));
    }

    [Fact]
    public void Text_without_secrets_comes_back_unchanged()
    {
        var masker = new SecretMasker(["segredo"]);

        Assert.Equal("nada a esconder aqui", masker.Mask("nada a esconder aqui"));
    }

    [Fact]
    public void No_secrets_leaves_everything_untouched()
    {
        Assert.Equal("qualquer texto", new SecretMasker([]).Mask("qualquer texto"));
    }

    [Fact]
    public void Empty_values_are_ignored_instead_of_masking_everything()
    {
        var masker = new SecretMasker(["", "segredo"]);

        Assert.Equal($"a {Mask} b", masker.Mask("a segredo b"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Null_and_empty_text_give_an_empty_string(string? text)
    {
        Assert.Equal(string.Empty, new SecretMasker(["segredo"]).Mask(text));
    }
}
