namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>Configuração do adaptador do Claude Code (seção <c>Claude</c> do appsettings).</summary>
public sealed class ClaudeCodeSettings
{
    public const string SectionName = "Claude";

    /// <summary>Nome ou caminho do executável. Por padrão <c>claude</c>, procurado no PATH.</summary>
    public string BinaryPath { get; set; } = "claude";

    /// <summary>Por quanto tempo o status do ambiente fica em cache (a interface o consulta com frequência).</summary>
    public TimeSpan StatusCacheDuration { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Limite para comandos locais e rápidos (<c>--version</c>, <c>auth status</c>, <c>--help</c>).</summary>
    public TimeSpan QuickCommandTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>Limite do <c>claude mcp list</c>, que conecta em cada integração para saber se responde.</summary>
    public TimeSpan McpListTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Limite do teste de modelo, que faz uma chamada de verdade ao Claude Code.</summary>
    public TimeSpan ModelTestTimeout { get; set; } = TimeSpan.FromSeconds(90);

    /// <summary>Leitura de variáveis de ambiente; trocável nos testes para não mexer no ambiente do processo.</summary>
    public Func<string, string?> GetEnvironmentVariable { get; set; } = Environment.GetEnvironmentVariable;
}
