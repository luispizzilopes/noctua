using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Settings;

/// <summary>
/// Pasta de dados da instância: <c>~/.noctua</c> ou a indicada por <c>NOCTUA_HOME</c>.
/// </summary>
public sealed class NoctuaPaths : IInstanceEnvironment
{
    public const string HomeEnvironmentVariable = "NOCTUA_HOME";
    public const string DefaultFolderName = ".noctua";

    public string Root { get; }
    public string DataFolder => Root;
    public string Database => Path.Combine(Root, "noctua.db");
    public string Logs => Path.Combine(Root, "logs");
    public string Tmp => Path.Combine(Root, "tmp");
    public string Worktrees => Path.Combine(Root, "worktrees");
    public string Artifacts => Path.Combine(Root, "artifacts");
    public string Keys => Path.Combine(Root, "keys");

    public NoctuaPaths(string root)
    {
        if (string.IsNullOrWhiteSpace(root))
            throw new ArgumentException("A pasta de dados do Noctua não pode ser vazia.", nameof(root));

        Root = Path.GetFullPath(root);
    }

    /// <summary>
    /// Resolve a pasta na ordem: valor configurado explicitamente, variável
    /// <c>NOCTUA_HOME</c>, <c>~/.noctua</c>.
    /// </summary>
    public static NoctuaPaths Resolve(string? configuredHome = null)
    {
        if (!string.IsNullOrWhiteSpace(configuredHome))
            return new NoctuaPaths(configuredHome);

        var fromEnvironment = Environment.GetEnvironmentVariable(HomeEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
            return new NoctuaPaths(fromEnvironment);

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new NoctuaPaths(Path.Combine(home, DefaultFolderName));
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Logs);
        Directory.CreateDirectory(Tmp);
        Directory.CreateDirectory(Worktrees);
        Directory.CreateDirectory(Artifacts);
        Directory.CreateDirectory(Keys);

        // As chaves decifram os segredos do banco: só o dono da conta pode entrar nesta pasta.
        if (OperatingSystem.IsWindows())
            RestrictToCurrentUser(Keys);
        else
            File.SetUnixFileMode(Keys, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    /// <summary>
    /// Windows: tira as permissões herdadas da pasta e deixa só o usuário atual. Se o disco não aceitar ACL (ex.: FAT), segue
    /// sem isso: as chaves continuam cifradas pelo DPAPI do usuário.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static void RestrictToCurrentUser(string folder)
    {
        try
        {
            var user = WindowsIdentity.GetCurrent().User;
            if (user is null)
                return;

            var info = new DirectoryInfo(folder);
            var security = info.GetAccessControl();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            foreach (FileSystemAccessRule rule in security.GetAccessRules(includeExplicit: true, includeInherited: false, typeof(SecurityIdentifier)))
                security.RemoveAccessRuleAll(rule);
            security.AddAccessRule(new FileSystemAccessRule(
                user, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
            info.SetAccessControl(security);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException or InvalidOperationException)
        {
            // Sem ACL neste disco: o DPAPI continua protegendo o conteúdo das chaves.
        }
    }
}
