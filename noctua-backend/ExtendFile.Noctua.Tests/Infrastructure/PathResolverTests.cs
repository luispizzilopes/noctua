using ExtendFile.Noctua.Domain.Modules.Workspace.Services;
using ExtendFile.Noctua.Infrastructure.Services.Paths;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Resolução de links simbólicos em disco real.</summary>
public class PathResolverTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly PathResolver _resolver = new();

    public void Dispose() => _temp.Dispose();

    private string Dir(string name)
    {
        var path = _temp.Combine(name);
        Directory.CreateDirectory(path);
        return path;
    }

    private static bool CanLink => !OperatingSystem.IsWindows();

    [Fact]
    public void Existing_directory_resolves_to_itself_without_trailing_slash()
    {
        var real = Dir("real");

        var resolved = _resolver.Resolve(real + Path.DirectorySeparatorChar);

        Assert.True(resolved.Exists);
        Assert.True(resolved.IsDirectory);
        Assert.Equal(real, resolved.FullPath);
        Assert.EndsWith(Path.DirectorySeparatorChar + "real", resolved.CanonicalPath);
    }

    [Fact]
    public void Dot_dot_segments_are_normalized()
    {
        var real = Dir("real");

        var resolved = _resolver.Resolve(Path.Combine(real, "..", "real"));

        Assert.Equal(real, resolved.FullPath);
        Assert.True(resolved.Exists);
    }

    [Fact]
    public void Missing_path_is_reported_as_not_existing()
    {
        var resolved = _resolver.Resolve(_temp.Combine("nao-existe"));

        Assert.False(resolved.Exists);
        Assert.False(resolved.IsDirectory);
    }

    [Fact]
    public void A_file_exists_but_is_not_a_directory()
    {
        var file = _temp.Combine("arquivo.txt");
        File.WriteAllText(file, "x");

        var resolved = _resolver.Resolve(file);

        Assert.True(resolved.Exists);
        Assert.False(resolved.IsDirectory);
    }

    [Fact]
    public void Symlink_to_a_directory_resolves_to_the_target()
    {
        if (!CanLink) return;
        var real = Dir("real");
        var link = _temp.Combine("atalho");
        Directory.CreateSymbolicLink(link, real);

        var resolved = _resolver.Resolve(link);

        Assert.Equal(link, resolved.FullPath);
        Assert.Equal(_resolver.Resolve(real).CanonicalPath, resolved.CanonicalPath);
        Assert.NotEqual(resolved.FullPath, resolved.CanonicalPath);
        Assert.True(resolved.IsDirectory);
    }

    [Fact]
    public void Relative_link_target_is_resolved_from_the_links_own_folder()
    {
        if (!CanLink) return;
        var real = Dir("real");
        Directory.CreateSymbolicLink(_temp.Combine("atalho"), "real");

        var resolved = _resolver.Resolve(_temp.Combine("atalho"));

        Assert.Equal(_resolver.Resolve(real).CanonicalPath, resolved.CanonicalPath);
    }

    [Fact]
    public void A_link_in_the_middle_of_the_path_is_resolved_too()
    {
        if (!CanLink) return;
        var real = Dir("real");
        Directory.CreateDirectory(Path.Combine(real, "sub"));
        Directory.CreateSymbolicLink(_temp.Combine("atalho"), real);

        var resolved = _resolver.Resolve(Path.Combine(_temp.Combine("atalho"), "sub"));

        Assert.True(resolved.IsDirectory);
        Assert.Equal(Path.Combine(_resolver.Resolve(real).CanonicalPath, "sub"), resolved.CanonicalPath);
    }

    [Fact]
    public void Chained_links_are_followed_to_the_final_target()
    {
        if (!CanLink) return;
        var real = Dir("real");
        Directory.CreateSymbolicLink(_temp.Combine("b"), real);
        Directory.CreateSymbolicLink(_temp.Combine("a"), _temp.Combine("b"));

        var resolved = _resolver.Resolve(_temp.Combine("a"));

        Assert.Equal(_resolver.Resolve(real).CanonicalPath, resolved.CanonicalPath);
    }

    [Fact]
    public void Link_to_a_missing_target_does_not_exist()
    {
        if (!CanLink) return;
        Directory.CreateSymbolicLink(_temp.Combine("quebrado"), _temp.Combine("sumiu"));

        var resolved = _resolver.Resolve(_temp.Combine("quebrado"));

        Assert.False(resolved.Exists);
    }

    [Fact]
    public void Link_cycle_is_detected_instead_of_looping_forever()
    {
        if (!CanLink) return;
        Directory.CreateSymbolicLink(_temp.Combine("a"), _temp.Combine("b"));
        Directory.CreateSymbolicLink(_temp.Combine("b"), _temp.Combine("a"));

        var resolved = _resolver.Resolve(_temp.Combine("a"));

        Assert.False(resolved.Exists);
        Assert.False(resolved.IsDirectory);
    }

    [Fact]
    public void Links_in_the_system_temp_folder_are_resolved_on_macos()
    {
        // No macOS /var é um link para /private/var: prova que componentes do meio são resolvidos.
        if (!OperatingSystem.IsMacOS()) return;
        var real = Dir("real");
        if (!real.StartsWith("/var/", StringComparison.Ordinal)) return;

        var resolved = _resolver.Resolve(real);

        Assert.StartsWith("/private/var/", resolved.CanonicalPath);
    }

    [Fact]
    public void Accessible_means_an_existing_readable_directory()
    {
        var real = Dir("real");
        var file = _temp.Combine("arquivo.txt");
        File.WriteAllText(file, "x");

        Assert.True(_resolver.IsAccessible(real));
        Assert.False(_resolver.IsAccessible(_temp.Combine("nao-existe")));
        Assert.False(_resolver.IsAccessible(file));
    }

    [Fact]
    public void Directory_without_read_permission_is_not_accessible()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root") return;
        var locked = Dir("trancada");
        File.WriteAllText(Path.Combine(locked, "x"), "x");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            Assert.False(_resolver.IsAccessible(locked));
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void Symlink_to_a_sensitive_folder_is_only_caught_after_resolution()
    {
        // Cenário da spec: ~/atalho aponta para ~/.ssh.
        if (!CanLink) return;
        var home = Dir("home");
        var ssh = Path.Combine(home, ".ssh");
        Directory.CreateDirectory(ssh);
        var shortcut = Path.Combine(home, "atalho");
        Directory.CreateSymbolicLink(shortcut, ssh);
        var policy = new SensitivePathPolicy([home, _resolver.Resolve(home).CanonicalPath], [_temp.Combine("dados")]);

        var resolved = _resolver.Resolve(shortcut);

        Assert.False(policy.Check(resolved.FullPath).IsError);      // o nome "atalho" não denuncia nada
        var blocked = policy.Check(resolved.CanonicalPath);          // o destino, sim
        Assert.True(blocked.IsError);
        Assert.Equal("Workspace.Path.Sensitive", Assert.Single(blocked.Errors).Code);
    }
}
