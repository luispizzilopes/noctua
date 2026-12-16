using ExtendFile.Noctua.Infrastructure.Services.Secrets;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.DataProtection;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Cifragem real com chaves em pasta temporária.</summary>
public class SecretProtectionTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private DataProtectionSecretProtector ProtectorFor(string keysFolder)
        => new(DataProtectionProvider.Create(new DirectoryInfo(_temp.Combine(keysFolder))));

    [Fact]
    public void Value_round_trips_including_unicode_and_multiple_lines()
    {
        var protector = ProtectorFor("chaves");
        const string secret = "senha-ção/日本\nsegunda linha \"com aspas\"";

        var payload = protector.Protect(secret);

        Assert.True(protector.TryUnprotect(payload, out var plaintext));
        Assert.Equal(secret, plaintext);
    }

    [Fact]
    public void Stored_payload_is_not_the_plaintext_and_does_not_contain_it()
    {
        var protector = ProtectorFor("chaves");
        const string secret = "SENHA-SUPER-SECRETA-123";

        var payload = protector.Protect(secret);

        Assert.DoesNotContain(secret, payload);
        Assert.NotEqual(secret, payload);
        Assert.NotEqual(payload, protector.Protect(secret));   // IV aleatório: nunca o mesmo texto cifrado
    }

    [Fact]
    public void Another_keys_folder_cannot_decrypt()
    {
        var payload = ProtectorFor("maquina-a").Protect("segredo");

        var readable = ProtectorFor("maquina-b").TryUnprotect(payload, out var plaintext);

        Assert.False(readable);
        Assert.Equal(string.Empty, plaintext);
    }

    [Fact]
    public void Same_keys_folder_decrypts_after_a_restart()
    {
        var payload = ProtectorFor("chaves").Protect("segredo");

        var afterRestart = ProtectorFor("chaves");

        Assert.True(afterRestart.TryUnprotect(payload, out var plaintext));
        Assert.Equal("segredo", plaintext);
    }

    [Theory]
    [InlineData("")]
    [InlineData("texto qualquer")]
    [InlineData("!!!não-é-base64!!!")]
    [InlineData("CfDJ8AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Garbage_is_unreadable_instead_of_throwing(string payload)
    {
        Assert.False(ProtectorFor("chaves").TryUnprotect(payload, out _));
    }

    [Fact]
    public void Tampered_payload_is_unreadable()
    {
        var protector = ProtectorFor("chaves");
        var payload = protector.Protect("segredo");
        var tampered = payload[..^4] + (payload[^4] == 'A' ? "B" : "A") + payload[^3..];

        Assert.False(protector.TryUnprotect(tampered, out _));
    }

    [Fact]
    public void Keys_folder_is_private_to_the_owner()
    {
        if (OperatingSystem.IsWindows()) return;
        var paths = new NoctuaPaths(_temp.Combine("home"));

        paths.EnsureCreated();

        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
            File.GetUnixFileMode(paths.Keys));
    }
}
