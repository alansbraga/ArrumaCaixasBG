namespace ArrumaCaixasBG.SolucaoSardine;

public class ConfiguracaoXML
{
    public string PastaDestino { get; set; } = string.Empty;

    /// <summary>Tempo máximo, em segundos, que cada método Sardine pode usar por prateleira.</summary>
    public int LimiteSegundos { get; set; } = 10;
}