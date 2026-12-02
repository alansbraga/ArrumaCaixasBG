namespace ArrumaCaixasBG.Blazor.Codigo;

/// <summary>Um anúncio próprio, de patrocinador ou de afiliado, lido de wwwroot/propagandas.json.</summary>
public class Propaganda
{
    public string Titulo { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
    /// <summary>Endereço da imagem (opcional). Pode ser relativo a wwwroot ou uma URL completa.</summary>
    public string? Imagem { get; set; }
    /// <summary>Para onde o clique leva (opcional).</summary>
    public string? Link { get; set; }
    /// <summary>Texto do botão do link.</summary>
    public string TextoLink { get; set; } = "Saiba mais";
    /// <summary>Tipo do anúncio para o rótulo e o atributo rel do link: "patrocinado" ou "afiliado".</summary>
    public string Tipo { get; set; } = "patrocinado";
    public bool Ativo { get; set; } = true;
}

public class ConfiguracaoPropagandas
{
    /// <summary>Liga ou desliga todas as propagandas.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>A cada quantos por cento de progresso a propaganda muda (ex.: 25 troca em 0%, 25%, 50%, 75%).</summary>
    public int MudarACadaPercentual { get; set; } = 25;

    public List<Propaganda> Propagandas { get; set; } = new();
}
