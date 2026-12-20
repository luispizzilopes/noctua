using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Workspace.Services;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Política pura de pastas sensíveis (RN-P02): só caminhos, nenhum acesso a disco.</summary>
public class SensitivePathPolicyTests
{
    private const string Home = "/home/luis";

    private static SensitivePathPolicy Policy(string home = Home, string data = "/home/luis/.noctua")
        => new([home], [data]);

    private static void AssertBlocked(SensitivePathPolicy policy, string path, string? reasonContains = null)
    {
        var result = policy.Check(path);

        Assert.True(result.IsError, $"{path} deveria ser bloqueado");
        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorType.Validation, error.Type);
        Assert.Equal("Workspace.Path.Sensitive", error.Code);
        if (reasonContains is not null)
            Assert.Contains(reasonContains, error.Description);
    }

    private static void AssertAllowed(SensitivePathPolicy policy, string path)
        => Assert.False(policy.Check(path).IsError, $"{path} deveria ser aceito");

    [Fact]
    public void Home_folder_itself_is_blocked_with_or_without_trailing_slash()
    {
        var policy = Policy();

        AssertBlocked(policy, Home, "pasta pessoal inteira");
        AssertBlocked(policy, Home + "/", "pasta pessoal inteira");
        AssertBlocked(policy, "/home/luis/./", "pasta pessoal inteira");
    }

    [Fact]
    public void File_system_root_is_blocked()
    {
        AssertBlocked(Policy(), "/", "raiz do sistema");
    }

    [Theory]
    [InlineData("/home")]
    [InlineData("/home/")]
    public void Folders_that_contain_the_home_are_blocked(string path)
    {
        AssertBlocked(Policy(), path, "contém a pasta pessoal");
    }

    [Fact]
    public void Users_folder_is_blocked_on_a_macos_style_home()
    {
        var policy = Policy("/Users/luis", "/Users/luis/.noctua");

        AssertBlocked(policy, "/Users", "contém a pasta pessoal");
        AssertBlocked(policy, "/Users/luis");
        AssertAllowed(policy, "/Users/Shared");
    }

    [Theory]
    [InlineData("/home/luis/.ssh")]
    [InlineData("/home/luis/.ssh/keys")]
    [InlineData("/home/luis/.gnupg")]
    [InlineData("/home/luis/.aws")]
    [InlineData("/home/luis/.aws/sso/cache")]
    [InlineData("/home/luis/.kube")]
    [InlineData("/home/luis/.claude")]
    [InlineData("/home/luis/.claude/projects")]
    [InlineData("/home/luis/.config/gcloud")]
    [InlineData("/home/luis/.config/gcloud/configurations")]
    [InlineData("/home/luis/.config/gh")]
    [InlineData("/home/luis/.docker")]
    [InlineData("/home/luis/Library/Keychains")]
    public void Credential_folders_and_everything_inside_are_blocked(string path)
    {
        AssertBlocked(Policy(), path);
    }

    [Theory]
    [InlineData("/home/luis/.SSH")]
    [InlineData("/home/luis/.Ssh/keys")]
    [InlineData("/HOME/LUIS")]
    public void Comparison_ignores_case_because_some_file_systems_do(string path)
    {
        AssertBlocked(Policy(), path);
    }

    [Theory]
    [InlineData("/home/luis/.config")]
    [InlineData("/home/luis/Library")]
    [InlineData("/home/luis/.local/share")]
    public void Folders_that_contain_a_credential_folder_are_blocked(string path)
    {
        AssertBlocked(Policy(), path, "contém");
    }

    [Theory]
    [InlineData("/home/luis/.sshkeys")]
    [InlineData("/home/luis/.ssh-backup/notas")]
    [InlineData("/home/luis/.awsome")]
    [InlineData("/home/luis/.config/outro")]
    [InlineData("/home/luis/.config/ghost")]
    public void A_name_that_only_starts_like_a_blocked_folder_is_allowed(string path)
    {
        AssertAllowed(Policy(), path);
    }

    [Theory]
    [InlineData("/home/luis/projetos")]
    [InlineData("/home/luis/projetos/kerdos")]
    [InlineData("/home/luis/Documents/planilhas")]
    [InlineData("/home/outra-pessoa/projetos")]
    [InlineData("/tmp/trabalho")]
    [InlineData("/var/tmp/trabalho")]
    [InlineData("/private/var/folders/xx/T/trabalho")]
    [InlineData("/opt/projetos")]
    [InlineData("/mnt/dados/repos")]
    public void Ordinary_work_folders_are_allowed(string path)
    {
        AssertAllowed(Policy(), path);
    }

    [Theory]
    [InlineData("/etc")]
    [InlineData("/etc/ssh")]
    [InlineData("/usr")]
    [InlineData("/usr/local/bin")]
    [InlineData("/bin")]
    [InlineData("/System/Library")]
    [InlineData("/Library")]
    [InlineData("/proc/1")]
    public void System_folders_and_their_contents_are_blocked(string path)
    {
        AssertBlocked(Policy(), path, "sistema");
    }

    [Fact]
    public void Dot_dot_segments_are_resolved_before_checking()
    {
        var policy = Policy();

        AssertBlocked(policy, "/home/luis/projetos/../.ssh");
        AssertBlocked(policy, "/tmp/../etc");
        AssertAllowed(policy, "/home/luis/.ssh/../projetos");
    }

    [Fact]
    public void Noctua_data_folder_is_blocked_inside_ancestors_and_all()
    {
        var policy = Policy(data: "/opt/noctua-data");

        AssertBlocked(policy, "/opt/noctua-data", "pasta de dados");
        AssertBlocked(policy, "/opt/noctua-data/keys", "pasta de dados");
        // A mensagem traz o caminho normalizado do sistema (no Windows, "D:\opt\noctua-data").
        AssertBlocked(policy, "/opt", "contém " + Path.GetFullPath("/opt/noctua-data"));
        AssertAllowed(policy, "/opt/outra-coisa");
        AssertAllowed(policy, "/opt/noctua-data-backup");
    }

    [Fact]
    public void Default_data_folder_inside_the_home_is_blocked()
    {
        var policy = Policy();

        AssertBlocked(policy, "/home/luis/.noctua", "pasta de dados");
        AssertBlocked(policy, "/home/luis/.noctua/keys");
    }

    [Fact]
    public void Every_known_form_of_the_home_and_data_folder_is_protected()
    {
        // Pasta pessoal e de dados também em forma canônica (ex.: /var → /private/var no macOS).
        var policy = new SensitivePathPolicy(
            ["/Users/luis", "/private/Users/luis"],
            ["/var/dados/noctua", "/private/var/dados/noctua"]);

        AssertBlocked(policy, "/private/Users/luis/.ssh");
        AssertBlocked(policy, "/private/var/dados/noctua/keys");
        AssertBlocked(policy, "/var/dados/noctua");
        AssertAllowed(policy, "/private/Users/luis/projetos");
    }

    // ---------- Windows (as pastas vêm das variáveis de ambiente; os caminhos são montados para o sistema que roda o teste)

    private static string WinRoot(params string[] parts) => Path.Combine(parts.Prepend(Path.GetFullPath("win-c")).ToArray());

    private static Func<string, string?> WindowsEnvironment => name => name switch
    {
        "SystemRoot" => WinRoot("Windows"),
        "ProgramFiles" => WinRoot("Program Files"),
        "ProgramFiles(x86)" => WinRoot("Program Files (x86)"),
        "ProgramData" => WinRoot("ProgramData"),
        "APPDATA" => WinRoot("Users", "luis", "AppData", "Roaming"),
        "LOCALAPPDATA" => WinRoot("Users", "luis", "AppData", "Local"),
        _ => null
    };

    private static SensitivePathPolicy WindowsPolicy()
    {
        var (system, credentials) = SensitivePathPolicy.WindowsProtectedFolders(WindowsEnvironment);
        return new SensitivePathPolicy([WinRoot("Users", "luis")], [WinRoot("Users", "luis", ".noctua")], system, credentials);
    }

    [Theory]
    [InlineData("Windows", "System32")]
    [InlineData("Program Files", "Git")]
    [InlineData("Program Files (x86)", "App")]
    [InlineData("ProgramData", "Pacote")]
    public void Windows_system_folders_are_blocked_with_everything_inside(string folder, string inside)
    {
        AssertBlocked(WindowsPolicy(), WinRoot(folder));
        AssertBlocked(WindowsPolicy(), WinRoot(folder, inside));
    }

    [Theory]
    [InlineData("Roaming", "GitHub CLI")]
    [InlineData("Roaming", "gcloud")]
    [InlineData("Roaming", "Microsoft/Credentials")]
    [InlineData("Roaming", "Microsoft/Protect")]
    [InlineData("Local", "Microsoft/Credentials")]
    public void Windows_credential_folders_are_blocked(string appData, string folder)
    {
        var path = WinRoot("Users", "luis", "AppData", appData, folder.Replace('/', Path.DirectorySeparatorChar));

        AssertBlocked(WindowsPolicy(), path);
        AssertBlocked(WindowsPolicy(), Path.Combine(path, "token"));
    }

    [Fact]
    public void Windows_protected_folders_ignore_missing_environment_variables()
    {
        var (system, credentials) = SensitivePathPolicy.WindowsProtectedFolders(_ => null);

        Assert.Empty(system);
        Assert.Empty(credentials);
    }

    [Fact]
    public void A_project_under_the_windows_home_stays_allowed()
        => AssertAllowed(WindowsPolicy(), WinRoot("Users", "luis", "projetos", "app"));

    [Fact]
    public void Error_message_names_the_folder_and_is_in_portuguese()
    {
        var error = Assert.Single(Policy().Check("/home/luis/.ssh/keys").Errors);

        Assert.Contains(Path.GetFullPath("/home/luis/.ssh/keys"), error.Description);
        Assert.Contains("não pode ser usada como espaço de trabalho", error.Description);
    }
}
