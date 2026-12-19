namespace ExtendFile.Noctua.Presentation.Settings;

public class HostSettings
{
    public const string SectionName = "Noctua";
    public const int DefaultPort = 15000;

    /// <summary>
    /// Nome local da instância (<c>http://noctua.localhost:15000</c>). Os navegadores resolvem <c>*.localhost</c> para a própria
    /// máquina (RFC 6761), então funciona sem configurar DNS; um apelido no arquivo hosts o estende a curl e ao Safari. É um nome
    /// fixo e único: nenhum outro nome, nem outro subdomínio de <c>.localhost</c>, é aceito (RN-P09, RN-O10).
    /// </summary>
    public const string LocalName = "noctua.localhost";

    /// <summary>Porta local. O endereço é sempre 127.0.0.1 (RN-P09).</summary>
    public int Port { get; set; } = DefaultPort;
}
