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
    ZYX,
    /// <summary>Primeiro a posição que mais encosta (paredes, teto e outras caixas), que deixa menos vão perdido;
    /// desempata pela posição mais baixa, mais ao fundo e mais à esquerda.</summary>
    Contato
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

/// <summary>Quais orientações são permitidas para as caixas.</summary>
public enum RestricaoOrientacao
{
    /// <summary>Qualquer uma das 6 rotações.</summary>
    Qualquer,
    /// <summary>Em pé, como livro: a menor medida da caixa nunca fica na vertical.</summary>
    EmPe,
    /// <summary>Deitada: a menor medida da caixa fica sempre na vertical.</summary>
    Deitada
}

/// <summary>Como as posições candidatas de uma caixa são geradas.</summary>
public enum ModoCandidatos
{
    /// <summary>Completo enquanto a prateleira tem poucas caixas e pontos extremos depois (onde o completo fica lento).</summary>
    Automatico,
    /// <summary>Todas as combinações de coordenadas X e Z das faces já colocadas. Mais completo, mais lento.</summary>
    Completo,
    /// <summary>Só pontos "extremos" (cantos junto às caixas já colocadas e às paredes): muito mais rápido.</summary>
    PontosExtremos
}

public readonly record struct Estrategia(
    OrdemEixos Eixos,
    PreferenciaOrientacao Orientacao,
    RestricaoOrientacao Restricao = RestricaoOrientacao.Qualquer);

public static class Orientacoes
{
    /// <summary>Diz se a orientação (l, a, p), com a na vertical, é permitida pela restrição.</summary>
    public static bool Permitida(RestricaoOrientacao restricao, double l, double a, double p)
    {
        if (restricao == RestricaoOrientacao.Qualquer)
            return true;
        const double eps = 1e-9;
        var menor = Math.Min(l, Math.Min(a, p));
        var maior = Math.Max(l, Math.Max(a, p));
        var deitada = a <= menor + eps;
        // Cubo: não há "em pé" nem "deitada" de verdade, então tudo vale.
        if (maior <= menor + eps)
            return true;
        return restricao == RestricaoOrientacao.Deitada ? deitada : !deitada;
    }
}
