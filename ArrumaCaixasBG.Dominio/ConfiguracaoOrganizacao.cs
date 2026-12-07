using ArrumaCaixasBG.Dominio.Gravidade;

namespace ArrumaCaixasBG.Dominio;

/// <summary>Quanto tempo/esforço os algoritmos de busca podem gastar por prateleira.</summary>
public enum NivelEsforco
{
    /// <summary>Poucas tentativas: usado para explorar muitas combinações (ex.: organizar tudo).</summary>
    Rapido,
    Normal,
    /// <summary>Mais tentativas: demora mais e costuma achar um pouco mais de aproveitamento.</summary>
    Profundo
}

/// <summary>
/// Opções que o usuário pode mudar na tela e que os algoritmos leem na hora de arrumar.
/// Uma instância única (singleton) é compartilhada pelas soluções e pela interface.
/// </summary>
public sealed class ConfiguracaoOrganizacao
{
    private double minApoio = 0.65;

    /// <summary>Fração mínima (0,3 a 1) da base de cada caixa que precisa estar apoiada.
    /// Menos apoio permite encaixar mais, com caixas mais "penduradas" nas vizinhas.</summary>
    public double MinApoio
    {
        get => minApoio;
        set => minApoio = Math.Clamp(value, 0.3, 1.0);
    }

    /// <summary>Quais orientações as caixas podem ter (qualquer, só em pé ou só deitada).</summary>
    public RestricaoOrientacao Orientacao { get; set; } = RestricaoOrientacao.Qualquer;

    /// <summary>Esforço dos algoritmos de busca. No navegador (uma só thread, mais lento) o padrão é o mais leve.</summary>
    public NivelEsforco Esforco { get; set; } = OperatingSystem.IsBrowser() ? NivelEsforco.Rapido : NivelEsforco.Normal;
}
