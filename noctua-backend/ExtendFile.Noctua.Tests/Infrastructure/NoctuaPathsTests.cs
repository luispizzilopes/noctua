using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

[Collection(EnvironmentVariableCollection.Name)]
public class NoctuaPathsTests
{
    [Fact]
    public void EnsureCreated_creates_all_subfolders()
    {
        using var temp = new TempDirectory();
        var paths = new NoctuaPaths(temp.Combine("home"));

        paths.EnsureCreated();

        Assert.True(Directory.Exists(paths.Logs));
        Assert.True(Directory.Exists(paths.Tmp));
        Assert.True(Directory.Exists(paths.Worktrees));
        Assert.True(Directory.Exists(paths.Keys));
        Assert.Equal(Path.Combine(paths.Root, "noctua.db"), paths.Database);
    }

    [Fact]
    public void The_keys_folder_is_only_for_the_owner()
    {
        using var temp = new TempDirectory();
        var paths = new NoctuaPaths(temp.Combine("home"));

        paths.EnsureCreated();

        if (OperatingSystem.IsWindows())
            AssertOnlyOwnerHasAccess(paths.Keys);
        else
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(paths.Keys));
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void AssertOnlyOwnerHasAccess(string folder)
    {
        var owner = System.Security.Principal.WindowsIdentity.GetCurrent().User;
        var rules = new DirectoryInfo(folder).GetAccessControl()
            .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(System.Security.Principal.SecurityIdentifier))
            .Cast<System.Security.AccessControl.FileSystemAccessRule>().ToList();

        Assert.NotEmpty(rules);
        foreach (var rule in rules)
            Assert.Equal(owner, rule.IdentityReference);
    }

    [Fact]
    public void Resolve_prefers_configured_value_then_environment_then_home()
    {
        var previous = Environment.GetEnvironmentVariable(NoctuaPaths.HomeEnvironmentVariable);
        try
        {
            // Resolve devolve o caminho completo do sistema (no Windows, "D:\tmp\noctua-x").
            Environment.SetEnvironmentVariable(NoctuaPaths.HomeEnvironmentVariable, "/tmp/noctua-x");
            Assert.Equal(Path.GetFullPath("/tmp/noctua-x"), NoctuaPaths.Resolve().Root);
            Assert.Equal(Path.GetFullPath("/tmp/noctua-config"), NoctuaPaths.Resolve("/tmp/noctua-config").Root);

            Environment.SetEnvironmentVariable(NoctuaPaths.HomeEnvironmentVariable, null);
            var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".noctua");
            Assert.Equal(expected, NoctuaPaths.Resolve().Root);
        }
        finally
        {
            Environment.SetEnvironmentVariable(NoctuaPaths.HomeEnvironmentVariable, previous);
        }
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public class EnvironmentVariableCollection
{
    public const string Name = "Variáveis de ambiente";
}
