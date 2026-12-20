using System.Text.Json;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>
/// Monta uma instância do CLI falso (<c>claude</c> ou <c>gh</c>): copia o executável de <c>ExtendFile.Noctua.Tests.FakeCli</c>
/// para uma pasta própria, com o nome que o Noctua procura, e grava o comportamento em <c>fake.json</c> ao lado dele.
/// Uma pasta por instância mantém os testes paralelos independentes.
/// </summary>
internal static class FakeCliInstaller
{
    private const string ProgramName = "ExtendFile.Noctua.Tests.FakeCli";

    static FakeCliInstaller()
    {
        // O executável é um apphost do .NET: ele procura o runtime em DOTNET_ROOT ou no local padrão. Quando o SDK foi
        // instalado em outra pasta (~/.dotnet), repassa-se o runtime que está rodando os testes.
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOTNET_ROOT")))
        {
            var runtime = new DirectoryInfo(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory());
            var root = runtime.Parent?.Parent?.Parent?.FullName;
            if (root is not null)
                Environment.SetEnvironmentVariable("DOTNET_ROOT", root);
        }
    }

    /// <summary>Cria <paramref name="directory"/> com o executável <paramref name="name"/> (sem extensão) e devolve o caminho dele.</summary>
    public static string Install(string directory, string name, object config)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "FakeCli");
        Directory.CreateDirectory(directory);

        var hostName = OperatingSystem.IsWindows() ? ProgramName + ".exe" : ProgramName;
        var installedHost = OperatingSystem.IsWindows() ? name + ".exe" : name;

        foreach (var file in Directory.GetFiles(source))
        {
            var fileName = Path.GetFileName(file);
            File.Copy(file, Path.Combine(directory, fileName == hostName ? installedHost : fileName), overwrite: true);
        }

        var executable = Path.Combine(directory, installedHost);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        File.WriteAllText(Path.Combine(directory, "fake.json"), JsonSerializer.Serialize(config));
        return executable;
    }
}
