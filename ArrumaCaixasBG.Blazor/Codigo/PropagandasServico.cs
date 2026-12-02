using System.Net.Http.Json;

namespace ArrumaCaixasBG.Blazor.Codigo;

/// <summary>Carrega (uma vez) as propagandas de wwwroot/propagandas.json. Se o arquivo faltar ou estiver inválido, simplesmente não há propagandas.</summary>
public class PropagandasServico
{
    private readonly HttpClient http;
    private ConfiguracaoPropagandas? configuracao;

    public PropagandasServico(HttpClient http)
    {
        this.http = http;
    }

    public async Task<ConfiguracaoPropagandas> ObterAsync()
    {
        if (configuracao is not null)
            return configuracao;
        try
        {
            configuracao = await http.GetFromJsonAsync<ConfiguracaoPropagandas>("propagandas.json") ?? new();
        }
        catch (Exception)
        {
            configuracao = new ConfiguracaoPropagandas { Ativo = false };
        }
        configuracao.Propagandas = configuracao.Propagandas.Where(p => p.Ativo).ToList();
        return configuracao;
    }

    /// <summary>Escolhe a propaganda para um percentual de progresso (0 a 100), trocando a cada N por cento.</summary>
    public static Propaganda? Escolher(ConfiguracaoPropagandas config, double percentual)
    {
        if (!config.Ativo || config.Propagandas.Count == 0)
            return null;
        var passo = Math.Max(1, config.MudarACadaPercentual);
        var indice = (int)(Math.Clamp(percentual, 0, 100) / passo);
        return config.Propagandas[indice % config.Propagandas.Count];
    }
}
