namespace ArrumaCaixasBG.Dominio;

/// <summary>
/// Bloco vazio (paralelepípedo alinhado aos eixos) dentro de uma prateleira, em mm.
/// X/Y/Z é o canto de menor X, menor altura e menor Z (mais perto da frente).
/// </summary>
public sealed record EspacoVazio(decimal X, decimal Y, decimal Z, decimal Largura, decimal Altura, decimal Profundidade)
{
    private const decimal Tolerancia = 1m;

    public decimal Volume => Largura * Altura * Profundidade;

    /// <summary>Cria uma prateleira do tamanho do espaço, para os algoritmos de organização trabalharem só nele.</summary>
    public Prateleira CriaPrateleira(string nome) => new()
    {
        Nome = nome,
        Largura = Largura,
        Altura = Altura,
        Profundidade = Profundidade
    };

    /// <summary>
    /// Procura o maior bloco vazio da prateleira cujo chão está firme: o fundo da prateleira ou o topo
    /// de caixas, que precisam cobrir todo o chão do bloco (sem caixas "flutuando").
    /// Blocos com alguma medida menor que <paramref name="medidaMinima"/> são ignorados, pois não cabe nenhuma caixa.
    /// </summary>
    public static async Task<EspacoVazio?> BuscarMaiorAsync(Prateleira prateleira, decimal medidaMinima,
        CancellationToken cancellationToken = default)
    {
        var caixas = prateleira.Caixas.ToArray();
        var largura = prateleira.Largura;
        var altura = prateleira.Altura;
        var fundo = prateleira.Profundidade;
        medidaMinima = Math.Max(medidaMinima, Tolerancia);

        var xs = Coordenadas(0, largura, caixas.Select(c => c.X), caixas.Select(c => c.X + c.Largura));
        var niveis = Coordenadas(0, 0, caixas.Select(c => c.Y + c.Altura));
        var tetos = Coordenadas(altura, altura, caixas.Select(c => c.Y));

        EspacoVazio? melhor = null;
        decimal melhorVolume = 0;

        foreach (var y1 in niveis)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (y1 + medidaMinima > altura + Tolerancia)
                continue;

            // Fora do topo das caixas que servem de chão, não há onde apoiar: vira obstáculo.
            var bloqueiosChao = new List<(decimal X1, decimal X2, decimal Z1, decimal Z2)>();
            if (y1 > Tolerancia)
            {
                var apoios = caixas.Where(c => Math.Abs(c.Y + c.Altura - y1) <= Tolerancia).ToArray();
                for (var i = 0; i + 1 < xs.Count; i++)
                {
                    var (a, b) = (xs[i], xs[i + 1]);
                    var cobertura = apoios
                        .Where(c => c.X < b - Tolerancia && c.X + c.Largura > a + Tolerancia)
                        .Select(c => (Inicio: c.Z, Fim: c.Z + c.Comprimento));
                    foreach (var (z1, z2) in Vazios(cobertura, fundo))
                        bloqueiosChao.Add((a, b, z1, z2));
                }
            }

            foreach (var y2 in tetos.Where(t => t - y1 >= medidaMinima).OrderByDescending(t => t))
            {
                if (largura * fundo * (y2 - y1) <= melhorVolume)
                    continue;

                var obstaculos = caixas
                    .Where(c => c.Y + c.Altura > y1 + Tolerancia && c.Y < y2 - Tolerancia)
                    .Select(c => (X1: c.X, X2: c.X + c.Largura, Z1: c.Z, Z2: c.Z + c.Comprimento))
                    .Concat(bloqueiosChao)
                    .ToArray();

                for (var i = 0; i < xs.Count; i++)
                {
                    for (var j = i + 1; j < xs.Count; j++)
                    {
                        var x1 = xs[i];
                        var x2 = xs[j];
                        if (x2 - x1 < medidaMinima || (x2 - x1) * fundo * (y2 - y1) <= melhorVolume)
                            continue;

                        var faixa = obstaculos
                            .Where(o => o.X1 < x2 - Tolerancia && o.X2 > x1 + Tolerancia)
                            .Select(o => (Inicio: o.Z1, Fim: o.Z2));
                        foreach (var (z1, z2) in Vazios(faixa, fundo))
                        {
                            var volume = (x2 - x1) * (z2 - z1) * (y2 - y1);
                            if (z2 - z1 < medidaMinima || volume <= melhorVolume)
                                continue;
                            melhorVolume = volume;
                            melhor = new EspacoVazio(x1, y1, z1, x2 - x1, y2 - y1, z2 - z1);
                        }
                    }
                }
            }

            await Cessao.CederSeNecessario(); // no navegador, deixa a tela respirar de tempos em tempos
        }

        return melhor;
    }

    /// <summary>Lista ordenada e sem repetições (a menos da tolerância) de coordenadas.</summary>
    private static List<decimal> Coordenadas(decimal primeira, decimal ultima, params IEnumerable<decimal>[] outras)
    {
        var todas = new[] { primeira, ultima }.Concat(outras.SelectMany(o => o)).OrderBy(v => v).ToList();
        var resultado = new List<decimal>();
        foreach (var v in todas)
            if (resultado.Count == 0 || v - resultado[^1] > Tolerancia)
                resultado.Add(v);
        return resultado;
    }

    /// <summary>Trechos livres de 0 até <paramref name="fim"/> que sobram depois dos intervalos ocupados.</summary>
    private static IEnumerable<(decimal Inicio, decimal Fim)> Vazios(IEnumerable<(decimal Inicio, decimal Fim)> ocupados, decimal fim)
    {
        var cursor = 0m;
        foreach (var (inicio, final) in ocupados.OrderBy(o => o.Inicio))
        {
            if (inicio - cursor > Tolerancia)
                yield return (cursor, inicio);
            cursor = Math.Max(cursor, final);
        }
        if (fim - cursor > Tolerancia)
            yield return (cursor, fim);
    }
}
