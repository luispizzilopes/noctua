using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Instance.Events;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Domain;

public class AccessTokenTests
{
    private static readonly string Hash = new('a', 64);
    private static readonly string OtherHash = new('b', 64);

    private static AccessToken NewToken(string? hash = null)
        => AccessToken.Issue(hash ?? Hash, FakeClock.DefaultNow).Value;

    [Fact]
    public void Issued_token_is_active_and_keeps_only_the_hash()
    {
        var token = NewToken();

        Assert.True(token.IsActive);
        Assert.Equal(Hash, token.TokenHash);
        Assert.Equal(FakeClock.DefaultNow, token.CreatedAtUtc);
        Assert.Null(token.RevokedAtUtc);
        Assert.NotEqual(Guid.Empty, token.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public void Issuing_with_a_malformed_hash_is_refused(string hash)
    {
        var result = AccessToken.Issue(hash, FakeClock.DefaultNow);

        Assert.Equal("AccessToken.Hash", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Matches_only_the_same_hash_regardless_of_case()
    {
        var token = NewToken(new string('a', 63) + "f");

        Assert.True(token.Matches(new string('a', 63) + "f"));
        Assert.True(token.Matches(new string('A', 63) + "F"));
        Assert.False(token.Matches(OtherHash));
        Assert.False(token.Matches("curto"));
        Assert.False(token.Matches(string.Empty));
    }

    [Fact]
    public void Revoking_marks_the_date_raises_the_event_and_stops_matching()
    {
        var token = NewToken();
        var revokedAt = FakeClock.DefaultNow.AddHours(1);

        var result = token.Revoke(revokedAt);

        Assert.False(result.IsError);
        Assert.False(token.IsActive);
        Assert.Equal(revokedAt, token.RevokedAtUtc);
        Assert.False(token.Matches(Hash));
        var @event = Assert.IsType<AccessTokenRevoked>(Assert.Single(token.DomainEvents));
        Assert.Equal(token.Id, @event.TokenId);
    }

    [Fact]
    public void Revoking_twice_is_refused_and_keeps_the_first_date()
    {
        var token = NewToken();
        token.Revoke(FakeClock.DefaultNow.AddHours(1));

        var result = token.Revoke(FakeClock.DefaultNow.AddHours(2));

        Assert.Equal(ErrorType.Conflict, Assert.Single(result.Errors).Type);
        Assert.Equal(FakeClock.DefaultNow.AddHours(1), token.RevokedAtUtc);
    }

    [Theory]
    [InlineData("nct_abcdefghijklmnopqrstuvwxyz0123456789ABCDEFG", true)]
    [InlineData("Bearer nct_abcdefghijklmnop", false)]
    [InlineData("kdp_abcdefghijklmnopqrstuvwxyz", false)]
    [InlineData("nct_", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_strings_shaped_like_a_token_are_worth_hashing(string? raw, bool expected)
    {
        Assert.Equal(expected, AccessToken.LooksLikeToken(raw));
    }
}
