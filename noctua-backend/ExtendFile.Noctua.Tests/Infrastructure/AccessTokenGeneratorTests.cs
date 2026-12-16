using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using ExtendFile.Noctua.Infrastructure.Services.Security;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public partial class AccessTokenGeneratorTests
{
    [GeneratedRegex("^nct_[A-Za-z0-9_-]{43}$")]
    private static partial Regex TokenFormat();

    private readonly AccessTokenGenerator _generator = new();

    [Fact]
    public void Generated_token_has_the_nct_prefix_and_256_bits_of_randomness()
    {
        var generated = _generator.Generate();

        Assert.Matches(TokenFormat(), generated.Token);
        Assert.True(AccessToken.LooksLikeToken(generated.Token));
    }

    [Fact]
    public void Generated_tokens_are_unique()
    {
        var tokens = Enumerable.Range(0, 200).Select(_ => _generator.Generate().Token).ToHashSet();

        Assert.Equal(200, tokens.Count);
    }

    [Fact]
    public void Hash_is_lowercase_sha256_hex_and_never_equals_the_token()
    {
        var generated = _generator.Generate();

        Assert.Matches("^[0-9a-f]{64}$", generated.Hash);
        Assert.NotEqual(generated.Token, generated.Hash);
        Assert.Equal(generated.Hash, _generator.Hash(generated.Token));
    }

    [Fact]
    public void Hash_matches_the_known_sha256_vector()
    {
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", _generator.Hash("abc"));
    }

    [Fact]
    public void Hash_produced_by_the_generator_is_accepted_by_the_aggregate()
    {
        var generated = _generator.Generate();

        var token = AccessToken.Issue(generated.Hash, DateTime.UnixEpoch).Value;

        Assert.True(token.Matches(_generator.Hash(generated.Token)));
        Assert.False(token.Matches(_generator.Hash(_generator.Generate().Token)));
    }
}
