namespace ArrumaCaixasBG.Dominio;

/// <summary>
/// "Prateleira" sem limites que guarda as caixas que ficaram de fora da organização.
/// As caixas ficam deitadas no chão, lado a lado, só para poderem ser vistas, pesquisadas e trocadas.
/// </summary>
public static class SemPrateleira
{
    public const string Nome = "Sem Prateleira";

    /// <summary>Largura (mm) em que as caixas são enfileiradas antes de começar outra fileira.</summary>
    private const decimal LarguraFileira = 1000m;

    public static Prateleira Criar(IEnumerable<Caixa> caixas)
    {
        var prateleira = new Prateleira { Nome = Nome, SemLimite = true, Ordem = int.MaxValue };
        prateleira.SubstituiCaixas(caixas.Select(c => Nova(c)));
        Reorganizar(prateleira);
        return prateleira;
    }

    public static CaixaArrumada Nova(Caixa c) => new()
    {
        Nome = c.Nome,
        Peso = c.Peso,
        Largura = c.Largura,
        Altura = c.Altura,
        Comprimento = c.Comprimento
    };

    /// <summary>Recalcula a posição de cada caixa e as medidas da área.</summary>
    public static void Reorganizar(Prateleira prateleira)
    {
        var lista = prateleira.Caixas.OrderBy(c => c.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
        decimal x = 0, z = 0, fundoFileira = 0, maiorX = 0, maiorAltura = 0;
        foreach (var c in lista)
        {
            if (x > 0 && x + c.Largura > LarguraFileira)
            {
                x = 0;
                z += fundoFileira;
                fundoFileira = 0;
            }
            c.X = x;
            c.Y = 0;
            c.Z = z;
            x += c.Largura;
            maiorX = Math.Max(maiorX, x);
            fundoFileira = Math.Max(fundoFileira, c.Comprimento);
            maiorAltura = Math.Max(maiorAltura, c.Altura);
        }
        prateleira.Largura = Math.Max(maiorX, 1);
        prateleira.Profundidade = Math.Max(z + fundoFileira, 1);
        prateleira.Altura = Math.Max(maiorAltura, 1);
        prateleira.SubstituiCaixas(lista);
    }
}
