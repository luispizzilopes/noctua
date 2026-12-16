using System.Diagnostics;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Repositórios git reais em pasta temporária (nunca mocka o git), isolados da configuração do usuário.</summary>
public static class GitTestHelper
{
    public static string Run(string workingDirectory, params string[] args)
    {
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        // -c: identidade e sem assinatura, para não depender do ~/.gitconfig de quem roda os testes.
        foreach (var arg in new[] { "-c", "user.name=Teste", "-c", "user.email=teste@noctua.local", "-c", "commit.gpgsign=false" })
            info.ArgumentList.Add(arg);
        foreach (var arg in args)
            info.ArgumentList.Add(arg);

        info.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        info.Environment["GIT_TERMINAL_PROMPT"] = "0";

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', args)} falhou ({process.ExitCode}): {error}");

        return output.Trim();
    }

    /// <summary>Cria e inicializa um repositório na branch indicada, opcionalmente já com um commit.</summary>
    public static string InitRepository(string directory, string branch = "main", bool commit = true)
    {
        Directory.CreateDirectory(directory);
        Run(directory, "init", "-b", branch);

        if (commit)
            Run(directory, "commit", "--allow-empty", "-m", "inicial");

        return directory;
    }

    /// <summary>Repositório com um remoto <c>origin</c> (repositório bare local) e a branch base já enviada.</summary>
    public static (string Repository, string Remote) InitRepositoryWithRemote(string directory, string remoteDirectory, string branch = "main")
    {
        Directory.CreateDirectory(remoteDirectory);
        Run(remoteDirectory, "init", "--bare", "-b", branch);

        InitRepository(directory, branch);
        File.WriteAllText(Path.Combine(directory, "README.md"), "kerdos\n");
        Run(directory, "add", "-A");
        Run(directory, "commit", "-m", "readme");
        Run(directory, "remote", "add", "origin", remoteDirectory);
        Run(directory, "push", "-u", "origin", branch);
        return (directory, remoteDirectory);
    }
}
