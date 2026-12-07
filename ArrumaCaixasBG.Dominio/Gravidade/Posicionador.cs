namespace ArrumaCaixasBG.Dominio.Gravidade;

/// <summary>Posição escolhida para uma caixa (já com a orientação): X, Y, Z e as medidas L (X), A (Y, vertical), P (Z).</summary>
public readonly record struct Colocacao(double X, double Y, double Z, double L, double A, double P);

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

    private const int Pontuacoes = 5;

    private readonly Prateleira prateleira;
    private readonly double largura, altura, profundidade;
    private readonly double minApoio, tol, tolLimite;
    private Item[] itens = new Item[32];
    // Cópia em vetores separados (x0,x1,z0,z1,base,topo) só para o laço quente de avaliação.
    private double[] ax0 = new double[32], ax1 = new double[32], az0 = new double[32], az1 = new double[32], ay0 = new double[32], ay1 = new double[32];
    private int qtd;

    private readonly List<double> candX = new();
    private readonly List<double> candZ = new();
    private readonly List<double> pontosX = new();
    private readonly List<double> pontosZ = new();
    private readonly HashSet<long> pontosVistos = new();
    private readonly List<(double l, double a, double p)> orient = new(6);
    private readonly double[] atual = new double[Pontuacoes];
    private readonly double[] melhorPontuacao = new double[Pontuacoes];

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

    /// <summary>Como as posições candidatas são geradas ao inserir caixas (padrão: automático).</summary>
    public ModoCandidatos Modo { get; set; } = ModoCandidatos.Automatico;

    // A partir de quantas caixas já colocadas o modo automático troca para pontos extremos.
    private const int LimiteAutomatico = 30;

    /// <summary>Índice da rotação (entre as distintas e permitidas) usada na última colocação achada por <see cref="Avaliar(Caixa, Estrategia, out Colocacao, bool, int)"/>.</summary>
    public int OrientacaoEscolhida { get; private set; }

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
        return Apoio(x, y, z, l, p, -1);
    }

    // ignorar: índice de uma caixa que não conta como apoio (a própria, ao testar uma caixa já colocada).
    private bool Apoio(double x, double y, double z, double l, double p, int ignorar)
    {
        double area = 0, minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
        for (var i = 0; i < qtd; i++)
        {
            if (i == ignorar || Math.Abs(ay1[i] - y) > tol) continue;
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
        if (!Avaliar(caixa, est, out var c, girar)) return false;
        Inserir(caixa, c);
        return true;
    }

    /// <summary>Insere a caixa numa colocação obtida de <see cref="Avaliar"/> (vale enquanto nada mais for inserido).</summary>
    public void Inserir(Caixa caixa, Colocacao c) => Adicionar(new Item(caixa, c.X, c.Y, c.Z, c.L, c.A, c.P));

    /// <summary>
    /// Procura a melhor colocação da caixa segundo a estratégia, sem inserir.
    /// <paramref name="orientacaoPreferida"/> (0..5) tenta primeiro só essa rotação (o índice vale dentro das rotações
    /// permitidas e diferentes entre si); se ela não servir, tenta todas. -1 = sem preferência.
    /// </summary>
    public bool Avaliar(Caixa caixa, Estrategia est, out Colocacao melhor, bool girar = true, int orientacaoPreferida = -1)
        => Avaliar(caixa, est, out melhor, out _, girar, orientacaoPreferida);

    /// <summary>Igual a <see cref="Avaliar(Caixa, Estrategia, out Colocacao, bool, int)"/>, devolvendo também a razão de contato da melhor colocação (0..1).</summary>
    public bool Avaliar(Caixa caixa, Estrategia est, out Colocacao melhor, out double contato, bool girar = true, int orientacaoPreferida = -1)
    {
        melhor = default;
        contato = 0;
        if ((double)caixa.Volume > VolumeLivre + 1e-6) return false;

        MontarOrientacoes(caixa, girar, est.Restricao);
        if (orientacaoPreferida >= 0)
        {
            var i = orientacaoPreferida % orient.Count;
            if (AvaliarOrientacoes(est, i, i + 1, out melhor, out contato))
                return true;
        }
        return AvaliarOrientacoes(est, 0, orient.Count, out melhor, out contato);
    }

    /// <summary>Quantas rotações distintas e permitidas a caixa tem (o intervalo válido de <c>orientacaoPreferida</c>).</summary>
    public int QuantidadeOrientacoes(Caixa caixa, Estrategia est, bool girar = true)
    {
        MontarOrientacoes(caixa, girar, est.Restricao);
        return orient.Count;
    }

    private void MontarOrientacoes(Caixa caixa, bool girar, RestricaoOrientacao restricao)
    {
        var cl = (double)caixa.Largura;
        var ca = (double)caixa.Altura;
        var cp = (double)caixa.Comprimento;

        orient.Clear();
        Adiciona(cl, ca, cp);
        if (girar)
        {
            Adiciona(cl, cp, ca); Adiciona(ca, cl, cp); Adiciona(ca, cp, cl); Adiciona(cp, cl, ca); Adiciona(cp, ca, cl);
        }

        if (restricao != RestricaoOrientacao.Qualquer)
        {
            // Só vale se alguma rotação permitida couber na prateleira; senão a restrição é ignorada para esta caixa.
            var servem = false;
            foreach (var (l, a, p) in orient)
                if (Orientacoes.Permitida(restricao, l, a, p) && Cabe(l, a, p)) { servem = true; break; }
            if (servem)
                orient.RemoveAll(o => !Orientacoes.Permitida(restricao, o.l, o.a, o.p));
        }

        void Adiciona(double l, double a, double p)
        {
            if (!orient.Contains((l, a, p))) orient.Add((l, a, p));
        }
    }

    private bool Cabe(double l, double a, double p) => l <= largura + tol && a <= altura + tol && p <= profundidade + tol;

    private bool AvaliarOrientacoes(Estrategia est, int de, int ate, out Colocacao melhor, out double contato)
    {
        var achou = false;
        melhor = default;
        contato = 0;
        double bx = 0, by = 0, bz = 0, bl = 0, ba = 0, bp = 0;
        var bo = 0;
        var porContato = est.Eixos == OrdemEixos.Contato;
        var primeiroPorAltura = est.Eixos is OrdemEixos.YZX or OrdemEixos.YXZ;
        var primeiroPorFundo = est.Eixos == OrdemEixos.ZYX;

        for (var oi = de; oi < ate; oi++)
        {
            var (l, a, p) = orient[oi];
            if (!Cabe(l, a, p)) continue;

            var pares = Modo == ModoCandidatos.PontosExtremos || (Modo == ModoCandidatos.Automatico && qtd >= LimiteAutomatico);
            if (pares)
                GerarPontosExtremos(l, p);
            else
            {
                Candidatos(candX, l, largura, true);
                Candidatos(candZ, p, profundidade, false);
            }

            var nx = pares ? pontosX.Count : candX.Count;
            var nz = pares ? 1 : candZ.Count;
            for (var ix = 0; ix < nx; ix++)
            {
                for (var iz = 0; iz < nz; iz++)
                {
                    var x = pares ? pontosX[ix] : candX[ix];
                    var z = pares ? pontosZ[ix] : candZ[iz];
                    // Quem já perde no primeiro critério (altura ou fundo) não precisa nem checar o apoio.
                    if (achou && primeiroPorFundo && z > melhorPontuacao[0] + 1e-9) continue;
                    var y = Repouso(x, z, l, p);
                    if (y + a > altura + tol) continue;
                    if (achou && primeiroPorAltura && y > melhorPontuacao[0] + 1e-9) continue;
                    if (!ApoioOk(x, y, z, l, p)) continue;
                    var razao = porContato ? RazaoContato(x, y, z, l, a, p) : 0;
                    Pontuar(est, x, y, z, l, a, p, razao, atual);
                    if (!achou || Menor(atual, melhorPontuacao))
                    {
                        achou = true;
                        Array.Copy(atual, melhorPontuacao, Pontuacoes);
                        (bx, by, bz, bl, ba, bp) = (x, y, z, l, a, p);
                        bo = oi;
                        contato = razao;
                    }
                }
            }
        }

        if (!achou) return false;
        melhor = new Colocacao(bx, by, bz, bl, ba, bp);
        OrientacaoEscolhida = bo;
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
            Array.Resize(ref az0, n); Array.Resize(ref az1, n);
            Array.Resize(ref ay0, n); Array.Resize(ref ay1, n);
        }
        ax0[qtd] = item.X; ax1[qtd] = item.XFim; az0[qtd] = item.Z; az1[qtd] = item.ZFim; ay0[qtd] = item.Y; ay1[qtd] = item.YFim;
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

    /// <summary>
    /// Pontos extremos: para cada caixa colocada, os cantos que encostam nela (e nas paredes) com a nova caixa
    /// alinhada pela frente, por trás, pela esquerda ou pela direita, mais a projeção desses cantos até
    /// esbarrar em outra caixa. É O(n) pontos em vez de O(n²) combinações; a altura continua vindo da gravidade.
    /// </summary>
    private void GerarPontosExtremos(double l, double p)
    {
        pontosX.Clear();
        pontosZ.Clear();
        pontosVistos.Clear();
        var maxX = largura - l;
        var maxZ = profundidade - p;
        Ponto(0, 0);
        Ponto(maxX, 0);
        Ponto(0, maxZ);
        Ponto(maxX, maxZ);

        Span<double> xs = stackalloc double[4];
        Span<double> zs = stackalloc double[4];
        for (var i = 0; i < qtd; i++)
        {
            xs[0] = ax1[i]; xs[1] = ax0[i] - l; xs[2] = ax0[i]; xs[3] = ax1[i] - l;
            zs[0] = az1[i]; zs[1] = az0[i] - p; zs[2] = az0[i]; zs[3] = az1[i] - p;
            for (var a = 0; a < 4; a++)
            {
                for (var b = 0; b < 4; b++)
                    Ponto(xs[a], zs[b]);
                Ponto(xs[a], 0);
                Ponto(xs[a], maxZ);
                Ponto(0, zs[a]);
                Ponto(maxX, zs[a]);
            }

            // Canto da direita da caixa, projetado para a frente até esbarrar em outra caixa.
            double zp = 0;
            var xr = ax1[i];
            for (var j = 0; j < qtd; j++)
                if (ax0[j] <= xr + tol && ax1[j] > xr + tol && az1[j] <= az0[i] + tol && az1[j] > zp)
                    zp = az1[j];
            Ponto(xr, zp);

            // Canto de trás da caixa, projetado para a esquerda até esbarrar em outra caixa.
            double xp = 0;
            var zr = az1[i];
            for (var j = 0; j < qtd; j++)
                if (az0[j] <= zr + tol && az1[j] > zr + tol && ax1[j] <= ax0[i] + tol && ax1[j] > xp)
                    xp = ax1[j];
            Ponto(xp, zr);
        }

        void Ponto(double x, double z)
        {
            if (x < -tol || z < -tol || x > maxX + tol || z > maxZ + tol) return;
            x = Math.Clamp(x, 0, Math.Max(0, maxX));
            z = Math.Clamp(z, 0, Math.Max(0, maxZ));
            var chave = (long)Math.Round(x * 16) * 4_000_037L + (long)Math.Round(z * 16);
            if (pontosVistos.Add(chave))
            {
                pontosX.Add(x);
                pontosZ.Add(z);
            }
        }
    }

    // Parte da superfície da caixa (0..1) que encosta em paredes, teto, chão/apoio e outras caixas.
    private double RazaoContato(double x, double y, double z, double l, double a, double p)
    {
        double c = 0;
        double x1 = x + l, y1 = y + a, z1 = z + p;
        if (y <= tol)
            c += l * p;
        else
            for (var i = 0; i < qtd; i++)
            {
                if (Math.Abs(ay1[i] - y) > tol) continue;
                var dx = Math.Min(x1, ax1[i]) - Math.Max(x, ax0[i]);
                var dz = Math.Min(z1, az1[i]) - Math.Max(z, az0[i]);
                if (dx > tol && dz > tol) c += dx * dz;
            }
        if (y1 >= altura - tol) c += l * p;
        if (x <= tol) c += a * p;
        if (x1 >= largura - tol) c += a * p;
        if (z <= tol) c += l * a;
        if (z1 >= profundidade - tol) c += l * a;
        for (var i = 0; i < qtd; i++)
        {
            var dy = Math.Min(y1, ay1[i]) - Math.Max(y, ay0[i]);
            if (dy <= tol) continue;
            var dz = Math.Min(z1, az1[i]) - Math.Max(z, az0[i]);
            var dx = Math.Min(x1, ax1[i]) - Math.Max(x, ax0[i]);
            if (dz > tol && (Math.Abs(x - ax1[i]) <= tol || Math.Abs(x1 - ax0[i]) <= tol)) c += dy * dz;
            if (dx > tol && (Math.Abs(z - az1[i]) <= tol || Math.Abs(z1 - az0[i]) <= tol)) c += dy * dx;
        }
        return c / (2 * (l * a + a * p + l * p));
    }

    private static void Pontuar(Estrategia est, double x, double y, double z, double l, double a, double p, double razaoContato, double[] s)
    {
        var orientacao = est.Orientacao switch
        {
            PreferenciaOrientacao.MenorTopo => y + a,
            PreferenciaOrientacao.MenorBase => l * p,
            _ => -l * p
        };
        s[4] = 0;
        switch (est.Eixos)
        {
            case OrdemEixos.YZX: s[0] = y; s[1] = z; s[2] = x; s[3] = orientacao; break;
            case OrdemEixos.YXZ: s[0] = y; s[1] = x; s[2] = z; s[3] = orientacao; break;
            case OrdemEixos.ZYX: s[0] = z; s[1] = y; s[2] = x; s[3] = orientacao; break;
            default: s[0] = -razaoContato; s[1] = y; s[2] = z; s[3] = x; s[4] = orientacao; break;
        }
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

    /// <summary>
    /// Encosta as caixas na frente (Z menor) e na esquerda (X menor) sempre que isso não tira o apoio de
    /// ninguém, juntando o espaço vazio num bloco só em vez de deixar vãos entre as caixas.
    /// Devolve quantos deslocamentos fez.
    /// </summary>
    public int Compactar(int rodadasMaximas = 4)
    {
        var movimentos = 0;
        for (var rodada = 0; rodada < rodadasMaximas; rodada++)
        {
            var mudou = false;
            var ordem = Enumerable.Range(0, qtd)
                .OrderBy(i => ay0[i]).ThenBy(i => az0[i]).ThenBy(i => ax0[i])
                .ToArray();
            foreach (var i in ordem)
            {
                if (TentarDeslizar(i, eixoX: false)) { mudou = true; movimentos++; }
                if (TentarDeslizar(i, eixoX: true)) { mudou = true; movimentos++; }
            }
            if (!mudou) break;
        }
        return movimentos;
    }

    private bool TentarDeslizar(int i, bool eixoX)
    {
        // Até onde dá para ir sem bater em outra caixa que ocupa a mesma faixa de altura.
        var limite = 0.0;
        for (var j = 0; j < qtd; j++)
        {
            if (j == i) continue;
            if (Math.Min(ay1[i], ay1[j]) - Math.Max(ay0[i], ay0[j]) <= tol) continue;
            if (eixoX)
            {
                if (Math.Min(az1[i], az1[j]) - Math.Max(az0[i], az0[j]) <= tol) continue;
                if (ax1[j] <= ax0[i] + tol && ax1[j] > limite) limite = ax1[j];
            }
            else
            {
                if (Math.Min(ax1[i], ax1[j]) - Math.Max(ax0[i], ax0[j]) <= tol) continue;
                if (az1[j] <= az0[i] + tol && az1[j] > limite) limite = az1[j];
            }
        }
        var atualPos = eixoX ? ax0[i] : az0[i];
        var tamanho = eixoX ? ax1[i] - ax0[i] : az1[i] - az0[i];
        if (limite >= atualPos - 1e-6) return false;

        // Tenta o deslocamento completo; só vale se o apoio de todos continuar bom.
        if (Deslocar(i, eixoX, limite, tamanho))
            return true;
        return false;
    }

    private bool Deslocar(int i, bool eixoX, double novo, double tamanho)
    {
        var antigo = eixoX ? ax0[i] : az0[i];
        Mover(i, eixoX, novo, tamanho);
        var ok = ApoioDe(i);
        if (ok)
            for (var j = 0; j < qtd && ok; j++)
                if (j != i && Math.Abs(ay0[j] - ay1[i]) <= tol && ay0[j] > tol && !ApoioDe(j))
                    ok = false;
        if (!ok)
            Mover(i, eixoX, antigo, tamanho);
        else
            AtualizarItem(i);
        return ok;
    }

    private void Mover(int i, bool eixoX, double pos, double tamanho)
    {
        if (eixoX) { ax0[i] = pos; ax1[i] = pos + tamanho; }
        else { az0[i] = pos; az1[i] = pos + tamanho; }
    }

    private bool ApoioDe(int i)
    {
        if (ay0[i] <= tol) return true;
        return Apoio(ax0[i], ay0[i], az0[i], ax1[i] - ax0[i], az1[i] - az0[i], i);
    }

    private void AtualizarItem(int i)
    {
        var it = itens[i];
        itens[i] = it with { X = ax0[i], Z = az0[i] };
    }
}
