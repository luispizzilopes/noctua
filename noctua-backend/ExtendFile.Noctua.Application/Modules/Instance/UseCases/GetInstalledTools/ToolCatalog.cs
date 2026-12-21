namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstalledTools;

/// <param name="Commands">Comandos de versão a tentar; o programa do primeiro que responder vira <c>{bin}</c> nas sugestões.</param>
/// <param name="Suggestions">Comandos para liberar numa etapa; <c>{bin}</c> é o programa encontrado nesta máquina.</param>
public record ToolDefinition(
    string Id,
    string Name,
    string Category,
    string Description,
    bool Required,
    string[][] Commands,
    string[] Suggestions);

/// <summary>As ferramentas que automações costumam usar. Só estas são consultadas: nada além do catálogo é executado.</summary>
public static class ToolCatalog
{
    public const string Languages = "Linguagens";
    public const string Packages = "Gerenciadores de pacotes";
    public const string Tools = "Ferramentas";

    private static string[][] Version(string binary, string flag = "--version") => [[binary, flag]];

    public static readonly IReadOnlyList<ToolDefinition> All =
    [
        new("dotnet", ".NET", Languages, "Roda o backend do Noctua.", true, Version("dotnet"), ["{bin} build", "{bin} test", "{bin} run"]),
        new("node", "Node.js", Languages, "Necessário para o frontend e para scripts JavaScript.", true, Version("node"), ["{bin}"]),
        new("python", "Python", Languages, "Muito usado em scripts de relatórios, planilhas e gráficos.", false,
            [["python3", "--version"], ["python", "--version"], ["py", "-3", "--version"]], ["{bin}", "{bin} -m pip"]),
        new("java", "Java", Languages, "Projetos Java, Kotlin e Scala.", false, Version("java", "-version"), ["{bin}"]),
        new("go", "Go", Languages, "Projetos em Go.", false, Version("go", "version"), ["{bin} build", "{bin} test", "{bin} run"]),
        new("rust", "Rust", Languages, "Projetos em Rust (compilador).", false, Version("rustc"), ["rustc"]),
        new("ruby", "Ruby", Languages, "Scripts e projetos Ruby.", false, Version("ruby"), ["{bin}"]),
        new("php", "PHP", Languages, "Scripts e projetos PHP.", false, Version("php"), ["{bin}"]),
        new("deno", "Deno", Languages, "Scripts TypeScript e JavaScript.", false, Version("deno"), ["{bin} run", "{bin} test"]),
        new("bun", "Bun", Languages, "Scripts e projetos JavaScript.", false, Version("bun"), ["{bin} run", "{bin} test", "{bin} install"]),

        new("npm", "npm", Packages, "Instala pacotes e roda scripts do Node.js.", false, Version("npm"), ["{bin} test", "{bin} run", "{bin} install"]),
        new("pnpm", "pnpm", Packages, "Alternativa ao npm.", false, Version("pnpm"), ["{bin} test", "{bin} run", "{bin} install"]),
        new("yarn", "Yarn", Packages, "Alternativa ao npm.", false, Version("yarn"), ["{bin} test", "{bin} run", "{bin} install"]),
        new("pip", "pip", Packages, "Instala bibliotecas Python (pandas, openpyxl, matplotlib…).", false,
            [["pip3", "--version"], ["pip", "--version"]], ["{bin} install", "{bin} list"]),
        new("uv", "uv", Packages, "Gerenciador moderno de projetos Python.", false, Version("uv"), ["{bin} run", "{bin} pip"]),
        new("cargo", "Cargo", Packages, "Gerenciador de pacotes do Rust.", false, Version("cargo"), ["{bin} build", "{bin} test", "{bin} run"]),
        new("composer", "Composer", Packages, "Gerenciador de pacotes do PHP.", false, Version("composer"), ["{bin} install"]),
        new("maven", "Maven", Packages, "Build de projetos Java.", false, Version("mvn"), ["{bin} test", "{bin} package"]),
        new("gradle", "Gradle", Packages, "Build de projetos Java e Kotlin.", false, Version("gradle"), ["{bin} test", "{bin} build"]),

        new("git", "Git", Tools, "Controle de versão; necessário para automações de código.", true, Version("git"), ["{bin}"]),
        new("gh", "GitHub CLI", Tools, "Abre pull requests e consulta o GitHub.", false, Version("gh"), ["{bin} pr", "{bin} issue"]),
        new("docker", "Docker", Tools, "Roda contêineres.", false, Version("docker"), ["{bin} build", "{bin} run", "{bin} compose"]),
        new("make", "make", Tools, "Roda tarefas definidas em Makefile.", false, Version("make"), ["{bin}"]),
        new("curl", "curl", Tools, "Faz requisições HTTP pela linha de comando.", false, Version("curl"), ["{bin}"]),
        new("jq", "jq", Tools, "Lê e transforma JSON.", false, Version("jq"), ["{bin}"]),
        new("pandoc", "Pandoc", Tools, "Converte documentos (Markdown, Word, PDF…).", false, Version("pandoc"), ["{bin}"]),
    ];
}
