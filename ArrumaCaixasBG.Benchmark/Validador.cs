using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Gravidade;

namespace ArrumaCaixasBG.Benchmark;

/// <summary>Confere uma prateleira arrumada de forma independente do código dos algoritmos.</summary>
public static class Validador
{
    private const double Tol = 0.01;

    public static List<string> Conferir(Prateleira prateleira, double minApoio = 0.65, bool exigirApoio = true,
        RestricaoOrientacao restricao = RestricaoOrientacao.Qualquer)
    {
        var problemas = new List<string>();
        var cs = prateleira.Caixas.ToArray();
        double W = (double)prateleira.Largura, H = (double)prateleira.Altura, D = (double)prateleira.Profundidade;

        foreach (var c in cs)
        {
            double x = (double)c.X, y = (double)c.Y, z = (double)c.Z, l = (double)c.Largura, a = (double)c.Altura, p = (double)c.Comprimento;
            if (x < -Tol || y < -Tol || z < -Tol || x + l > W + Tol || y + a > H + Tol || z + p > D + Tol)
                problemas.Add($"{c.Nome} fora da prateleira");
        }
        for (var i = 0; i < cs.Length; i++)
            for (var j = i + 1; j < cs.Length; j++)
                if (Sobrepoe(cs[i], cs[j]))
                    problemas.Add($"{cs[i].Nome} colide com {cs[j].Nome}");
        foreach (var c in cs)
            if (!Orientacoes.Permitida(restricao, (double)c.Largura, (double)c.Altura, (double)c.Comprimento))
                problemas.Add($"{c.Nome} em orientacao nao permitida");
        if (cs.Select(c => c.Nome).Distinct().Count() != cs.Length)
            problemas.Add("nome repetido");

        if (exigirApoio)
            foreach (var c in cs)
            {
                double y = (double)c.Y;
                if (y <= Tol) continue;
                double l = (double)c.Largura, p = (double)c.Comprimento, x = (double)c.X, z = (double)c.Z;
                double area = 0;
                foreach (var o in cs)
                {
                    if (ReferenceEquals(o, c) || Math.Abs((double)(o.Y + o.Altura) - y) > Tol) continue;
                    var dx = Math.Min(x + l, (double)(o.X + o.Largura)) - Math.Max(x, (double)o.X);
                    var dz = Math.Min(z + p, (double)(o.Z + o.Comprimento)) - Math.Max(z, (double)o.Z);
                    if (dx > 0 && dz > 0) area += dx * dz;
                }
                if (area + 1e-6 < minApoio * l * p - Tol * (l + p))
                    problemas.Add($"{c.Nome} sem apoio ({area / (l * p):P0})");
            }
        return problemas;
    }

    private static bool Sobrepoe(CaixaArrumada a, CaixaArrumada b)
    {
        static bool Eixo(decimal a0, decimal al, decimal b0, decimal bl) =>
            Math.Min((double)(a0 + al), (double)(b0 + bl)) - Math.Max((double)a0, (double)b0) > Tol;
        return Eixo(a.X, a.Largura, b.X, b.Largura) && Eixo(a.Y, a.Altura, b.Y, b.Altura) && Eixo(a.Z, a.Comprimento, b.Z, b.Comprimento);
    }
}
