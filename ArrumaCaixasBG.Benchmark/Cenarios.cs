using ArrumaCaixasBG.Dominio;

namespace ArrumaCaixasBG.Benchmark;

/// <summary>
/// Cenários sintéticos e reproduzíveis (semente fixa). As medidas são aproximadas de caixas comuns de jogos
/// de tabuleiro (mm) e as prateleiras imitam nichos de estante tipo "cubos". Não são dados reais do usuário.
/// </summary>
public sealed record Cenario(string Nome, IReadOnlyList<Prateleira> Prateleiras, IReadOnlyList<Caixa> Caixas);

public static class Cenarios
{
    // (comprimento, largura, altura) com a caixa deitada; peso 0.
    private static readonly (string Nome, int C, int L, int A)[] Catalogo =
    {
        ("Colonizadores", 295, 215, 70), ("Carcassonne", 190, 190, 60), ("Bilhete de Trem", 295, 295, 75),
        ("Pandemia", 295, 295, 70), ("Azul", 295, 295, 65), ("Sete Maravilhas", 255, 255, 70),
        ("Dominio", 295, 215, 75), ("Splendor", 195, 195, 55), ("Gloomhaven", 400, 290, 180),
        ("Wingspan", 295, 295, 95), ("Terraforming", 295, 295, 120), ("Scythe", 380, 300, 70),
        ("Cartas pequeno", 100, 70, 40), ("Cartas medio", 120, 90, 45), ("Codenames", 235, 165, 60),
        ("Caixa grande", 380, 380, 75), ("Caixa larga", 400, 270, 90), ("Familia", 270, 270, 60),
        ("Expansao fina", 295, 215, 35), ("Expansao media", 295, 215, 50), ("Quadrada pequena", 160, 160, 60),
        ("Retangular fina", 330, 230, 45), ("Cooperativo", 305, 305, 85), ("Estrategia", 360, 270, 110),
    };

    public static IReadOnlyList<Cenario> Todos()
    {
        var cubos = Prateleiras("Cubo", 4, 330, 330, 390);
        var duplos = Prateleiras("Duplo", 2, 680, 330, 390);
        var largos = Prateleiras("Largo", 2, 1040, 330, 390);
        var misto = cubos.Concat(duplos).Concat(largos).ToList();
        return new[]
        {
            Um("Cubo unico, 40 caixas", Prateleiras("Cubo", 1, 330, 330, 390), 40, 1),
            Um("Duplo unico, 60 caixas", Prateleiras("Duplo", 1, 680, 330, 390), 60, 2),
            Um("Largo unico, 90 caixas", Prateleiras("Largo", 1, 1040, 330, 390), 90, 3),
            Um("Prateleira baixa 250mm, 50 caixas", Prateleiras("Baixa", 1, 800, 250, 300), 50, 4),
            Um("Mistura, 8 prateleiras e 110 caixas", misto, 110, 5),
            Um("Mistura apertada, 8 prateleiras e 160 caixas", misto, 160, 6),
            Um("Cubos, 4 prateleiras e 70 caixas", cubos, 70, 7),
            Um("Prateleira enorme 2400mm, 250 caixas", Prateleiras("Enorme", 1, 2400, 330, 390), 250, 8),
        };
    }

    private static Cenario Um(string nome, IReadOnlyList<Prateleira> prateleiras, int quantidade, int semente)
        => new(nome, prateleiras, Caixas(quantidade, semente));

    public static List<Prateleira> Prateleiras(string prefixo, int quantidade, int largura, int altura, int profundidade)
    {
        var lista = new List<Prateleira>();
        for (var i = 1; i <= quantidade; i++)
            lista.Add(new Prateleira { Nome = quantidade == 1 ? prefixo : $"{prefixo} {i}", Largura = largura, Altura = altura, Profundidade = profundidade, Ordem = i });
        return lista;
    }

    public static List<Caixa> Caixas(int quantidade, int semente)
    {
        var rnd = new Random(semente);
        var lista = new List<Caixa>();
        for (var i = 0; i < quantidade; i++)
        {
            var (nome, c, l, a) = Catalogo[rnd.Next(Catalogo.Length)];
            // Variações pequenas de fábrica; metade das caixas repete exatamente a medida do catálogo.
            int Jitter(int v) => rnd.NextDouble() < 0.5 ? v : v + rnd.Next(-5, 6);
            lista.Add(new Caixa { Nome = $"{nome} #{i + 1}", Comprimento = Jitter(c), Largura = Jitter(l), Altura = Jitter(a) });
        }
        return lista;
    }
}
