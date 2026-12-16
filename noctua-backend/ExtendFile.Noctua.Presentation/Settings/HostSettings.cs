namespace ExtendFile.Noctua.Presentation.Settings;

public class HostSettings
{
    public const string SectionName = "Noctua";
    public const int DefaultPort = 15000;

    /// <summary>Porta local. O endereço é sempre 127.0.0.1 (RN-P09).</summary>
    public int Port { get; set; } = DefaultPort;
}
