namespace ArrumaCaixasBG.Dominio.Gravidade;

/// <summary>Ordem em que os eixos são minimizados ao escolher a posição de uma caixa.
/// X = largura, Y = altura (vertical, gravidade), Z = profundidade.</summary>
public enum OrdemEixos
{
    /// <summary>Primeiro o mais baixo, depois o mais ao fundo, depois o mais à esquerda.</summary>
    YZX,
    /// <summary>Primeiro o mais baixo, depois o mais à esquerda, depois o mais ao fundo.</summary>
    YXZ,
    /// <summary>Primeiro o mais ao fundo (colunas/pilhas), depois o mais baixo, depois à esquerda.</summary>
    ZYX
}

/// <summary>Critério de desempate entre as orientações (rotações) possíveis de uma caixa.</summary>
public enum PreferenciaOrientacao
{
    /// <summary>Menor altura final (caixa deitada).</summary>
    MenorTopo,
    /// <summary>Menor área de base (caixa em pé, como livro).</summary>
    MenorBase,
    /// <summary>Maior área de base (caixa deitada, mais estável).</summary>
    MaiorBase
}

public readonly record struct Estrategia(OrdemEixos Eixos, PreferenciaOrientacao Orientacao);
