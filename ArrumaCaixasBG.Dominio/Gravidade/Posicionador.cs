namespace ArrumaCaixasBG.Dominio.Gravidade;

/// <summary>
/// Mantém o estado de uma prateleira e só aceita caixas fisicamente estáveis:
/// sem colisão, dentro dos limites e com apoio suficiente por baixo.
/// Convenção de eixos (a mesma do restante do projeto): X = Largura, Y = Altura (vertical), Z = Comprimento/Profundidade.
/// </summary>
public sealed class Posicionador
{
    public readonly record struct Item(Caixa Caixa, double X, double Y, double Z, double L, double A, double P)
    {
        public double XFim => X + L;
        public double YFim => Y + A;
        public double ZFim => Z + P;
    }

    private readonly Prateleira prateleira;
    private readonly double largura, altura, profundidade;
    private readonly double minApoio, tol, tolLimite;
    private Item[] itens = new Item[32];
    // Cópia em vetores separados (x0,x1,z0,z1,topo) só para o laço quente de avaliação.
    private double[] ax0 = new double[32], ax1 = new double[32], az0 = new double[32], az1 = new double[32], ay1 = new double[32];
    private int qtd;

    private readonly List<double> candX = new();
    private readonly List<double> candZ = new();

    /// <param name="minApoio">Fração mínima (0..1) da base da caixa que precisa estar apoiada. 1 = apoio total.</param>
    /// <param name="tolerancia">Tolerância (mesma unidade das caixas) para contato/sobreposição.</param>
    /// <param name="toleranciaLimite">Tolerância para extrapolar os limites da prateleira.</param>
    public Posicionador(Prateleira prateleira, double minApoio = 0.65, double tolerancia = 1e-6, double? toleranciaLimite = null)
    {
        this.prateleira = prateleira;
        largura = (double)prateleira.Largura;
        altura = (double)prateleira.Altura;
        profundidade = (double)prateleira.Profundidade;
        this.minApoio = minApoio;
        tol = tolerancia;
        tolLimite = toleranciaLimite ?? tolerancia;
    }

    public int Quantidade => qtd;
    public double VolumeUsado { get; private set; }
    public double VolumeTotal => largura * altura * profundidade;
    public double VolumeLivre => VolumeTotal - VolumeUsado;
    public double AlturaTopo { get; private set; }
    public IEnumerable<Item> Itens => itens.Take(qtd);

    public bool Contem(Caixa caixa)
    {
        for (var i = 0; i < qtd; i++)
            if (itens[i].Caixa.Equals(caixa)) return true;
        return false;
    }

    /// <summary>Altura em que uma base (x,z,l,p) pousa: topo mais alto entre as caixas sob ela.</summary>
    public double Repouso(double x, double z, double l, double p)
    {
        var y = 0.0;
        for (var i = 0; i < qtd; i++)
        {
            if (ay1[i] > y &&
                Math.Min(x + l, ax1[i]) - Math.Max(x, ax0[i]) > tol &&
                Math.Min(z + p, az1[i]) - Math.Max(z, az0[i]) > tol)
                y = ay1[i];
        }
        return y;
    }

    /// <summary>Verifica apoio: área de contato mínima e centro de massa sobre a região apoiada.</summary>
    public bool ApoioOk(double x, double y, double z, double l, double p)
    {
        if (y <= tol) return true; // chão da prateleira
        return Apoio(x, y, z, l, p);
    }

    private bool Apoio(double x, double y, double z, double l, double p)
    {
        double area = 0, minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
        for (var i = 0; i < qtd; i++)
        {
            if (Math.Abs(ay1[i] - y) > tol) continue;
            var x0 = Math.Max(x, ax0[i]);
            var x1 = Math.Min(x + l, ax1[i]);
            var z0 = Math.Max(z, az0[i]);
            var z1 = Math.Min(z + p, az1[i]);
            if (x1 - x0 <= tol || z1 - z0 <= tol) continue;
            area += (x1 - x0) * (z1 - z0);
            if (x0 < minX) minX = x0;
            if (x1 > maxX) maxX = x1;
            if (z0 < minZ) minZ = z0;
            if (z1 > maxZ) maxZ = z1;
        }
        if (area <= 0) return false;
        if (area + 1e-9 < minApoio * l * p) return false;
        var cx = x + l / 2;
        var cz = z + p / 2;
        return cx >= minX - 1e-9 && cx <= maxX + 1e-9 && cz >= minZ - 1e-9 && cz <= maxZ + 1e-9;
    }

    /// <summary>
    /// Tenta fixar a caixa numa posição X/Z e orientação já decididas; a altura é calculada (a caixa "cai" até apoiar).
    /// Usado para reassentar soluções de outros algoritmos.
    /// </summary>
    public bool TentarFixar(Caixa caixa, double x, double z, double l, double a, double p)
    {
        if (x < -tolLimite || z < -tolLimite) return false;
        if (x + l > largura + tolLimite || z + p > profundidade + tolLimite) return false;
        var y = Repouso(x, z, l, p);
        if (y + a > altura + tolLimite) return false;
        if (!ApoioOk(x, y, z, l, p)) return false;
        Adicionar(new Item(caixa, x, y, z, l, a, p));
        return true;
    }

    /// <summary>Procura a melhor posição estável (todas as rotações) segundo a estratégia e insere a caixa.</summary>
    public bool TentarInserir(Caixa caixa, Estrategia est, bool girar = true)
    {
        if ((double)caixa.Volume > VolumeLivre + 1e-6) return false;

        var cl = (double)caixa.Largura;
        var ca = (double)caixa.Altura;
        var cp = (double)caixa.Comprimento;

        var orient = new List<(double l, double a, double p)>(6);
        void Add(double l, double a, double p)
        {
            if (!orient.Contains((l, a, p))) orient.Add((l, a, p));
        }
        Add(cl, ca, cp);
        if (girar)
        {
            Add(cl, cp, ca); Add(ca, cl, cp); Add(ca, cp, cl); Add(cp, cl, ca); Add(cp, ca, cl);
        }

        var melhor = new double[4];
        var atual = new double[4];
        var achou = false;
        double bx = 0, by = 0, bz = 0, bl = 0, ba = 0, bp = 0;

        foreach (var (l, a, p) in orient)
        {
            if (l > largura + tol || a > altura + tol || p > profundidade + tol) continue;
            Candidatos(candX, l, largura, true);
            Candidatos(candZ, p, profundidade, false);

            foreach (var x in candX)
            {
                foreach (var z in candZ)
                {
                    var y = Repouso(x, z, l, p);
                    if (y + a > altura + tol) continue;
                    if (!ApoioOk(x, y, z, l, p)) continue;
                    Pontuar(est, x, y, z, l, a, p, atual);
                    if (!achou || Menor(atual, melhor))
                    {
                        achou = true;
                        Array.Copy(atual, melhor, 4);
                        (bx, by, bz, bl, ba, bp) = (x, y, z, l, a, p);
                    }
                }
            }
        }

        if (!achou) return false;
        Adicionar(new Item(caixa, bx, by, bz, bl, ba, bp));
        return true;
    }

    public Prateleira ParaPrateleira(int casas = 3)
    {
        var nova = new Prateleira
        {
            Nome = prateleira.Nome,
            Altura = prateleira.Altura,
            Largura = prateleira.Largura,
            Profundidade = prateleira.Profundidade,
            Ordem = prateleira.Ordem
        };
        nova.SubstituiCaixas(Itens.Select(i => new CaixaArrumada
        {
            Nome = i.Caixa.Nome,
            Peso = i.Caixa.Peso,
            X = Math.Round((decimal)i.X, casas),
            Y = Math.Round((decimal)i.Y, casas),
            Z = Math.Round((decimal)i.Z, casas),
            Largura = Math.Round((decimal)i.L, casas),
            Altura = Math.Round((decimal)i.A, casas),
            Comprimento = Math.Round((decimal)i.P, casas)
        }));
        return nova;
    }

    private void Adicionar(Item item)
    {
        if (qtd == itens.Length)
        {
            var n = qtd * 2;
            Array.Resize(ref itens, n);
            Array.Resize(ref ax0, n); Array.Resize(ref ax1, n);
            Array.Resize(ref az0, n); Array.Resize(ref az1, n); Array.Resize(ref ay1, n);
        }
        ax0[qtd] = item.X; ax1[qtd] = item.XFim; az0[qtd] = item.Z; az1[qtd] = item.ZFim; ay1[qtd] = item.YFim;
        itens[qtd++] = item;
        VolumeUsado += item.L * item.A * item.P;
        if (item.YFim > AlturaTopo) AlturaTopo = item.YFim;
    }

    // Posições candidatas num eixo: encostar nas paredes e nas faces das caixas já colocadas (ou alinhar com elas).
    private void Candidatos(List<double> destino, double tamanho, double limite, bool eixoX)
    {
        destino.Clear();
        var max = limite - tamanho;
        destino.Add(0);
        if (max > tol) destino.Add(max);
        for (var i = 0; i < qtd; i++)
        {
            var ini = eixoX ? ax0[i] : az0[i];
            var fim = eixoX ? ax1[i] : az1[i];
            Tenta(fim);
            Tenta(ini);
            Tenta(fim - tamanho);
            Tenta(ini - tamanho);
        }
        destino.Sort();
        var w = 0;
        for (var i = 0; i < destino.Count; i++)
            if (w == 0 || destino[i] - destino[w - 1] > tol)
                destino[w++] = destino[i];
        destino.RemoveRange(w, destino.Count - w);

        void Tenta(double v)
        {
            if (v >= -tol && v <= max + tol) destino.Add(Math.Clamp(v, 0, Math.Max(0, max)));
        }
    }

    private static void Pontuar(Estrategia est, double x, double y, double z, double l, double a, double p, double[] s)
    {
        switch (est.Eixos)
        {
            case OrdemEixos.YZX: s[0] = y; s[1] = z; s[2] = x; break;
            case OrdemEixos.YXZ: s[0] = y; s[1] = x; s[2] = z; break;
            default: s[0] = z; s[1] = y; s[2] = x; break;
        }
        s[3] = est.Orientacao switch
        {
            PreferenciaOrientacao.MenorTopo => y + a,
            PreferenciaOrientacao.MenorBase => l * p,
            _ => -l * p
        };
    }

    private static bool Menor(double[] a, double[] b)
    {
        for (var i = 0; i < a.Length; i++)
        {
            if (a[i] < b[i] - 1e-9) return true;
            if (a[i] > b[i] + 1e-9) return false;
        }
        return false;
    }
}
