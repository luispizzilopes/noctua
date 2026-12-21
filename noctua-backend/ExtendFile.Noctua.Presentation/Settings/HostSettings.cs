namespace ExtendFile.Noctua.Presentation.Settings;

public class HostSettings
{
    public const string SectionName = "Noctua";
    public const int DefaultPort = 15000;

    /// <summary>
    /// Nome local da instância (<c>http://noctua.internal:15000</c>). <c>.internal</c> é um sufixo reservado para uso privado e
    /// não resolve sozinho: o instalador grava um apelido no arquivo hosts (opcional) que o aponta para a própria máquina. É um nome
    /// fixo e único: nenhum outro nome, nem outro subdomínio de <c>.internal</c>, é aceito (RN-P09, RN-O10).
    /// </summary>
    public const string LocalName = "noctua.internal";

    /// <summary>Porta local. O endereço é sempre 127.0.0.1 (RN-P09).</summary>
    public int Port { get; set; } = DefaultPort;
}
