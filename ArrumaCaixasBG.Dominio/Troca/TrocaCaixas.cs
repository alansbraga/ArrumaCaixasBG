namespace ArrumaCaixasBG.Dominio.Troca;

/// <summary>Resultado de avaliar uma troca. Quando possível traz as novas listas de caixas das prateleiras envolvidas.</summary>
public sealed record ResultadoTroca(
    bool Possivel,
    string Motivo,
    IReadOnlyList<CaixaArrumada>? NovaOrigem = null,
    IReadOnlyList<CaixaArrumada>? NovaDestino = null);

/// <summary>Uma caixa que pode ser trocada pela escolhida: está em outra prateleira (ou na mesma) ou fora de todas.</summary>
public sealed record CandidatoTroca(
    string Nome,
    Prateleira? Prateleira,
    CaixaArrumada? NaPrateleira,
    Caixa? Livre,
    ResultadoTroca Avaliacao)
{
    public bool EstaFora => Livre is not null;
    public Caixa Caixa => (Caixa?)NaPrateleira ?? Livre!;
}

/// <summary>Resumo de uma troca já aplicada, para quem precisa acertar o que guarda das caixas livres.</summary>
public sealed record TrocaRealizada(string NomeA, string NomeB, bool BEstavaFora);

/// <summary>
/// Regras para trocar uma caixa por outra: a nova precisa caber no lugar da antiga (em qualquer rotação),
/// sem bater nas vizinhas e com apoio suficiente, e não pode deixar outra caixa sem apoio.
/// Quando as duas estão em prateleiras, cada uma precisa caber no lugar da outra.
/// Quando a outra está fora das prateleiras, só o lugar da caixa que sai precisa ser verificado.
/// Convenção de eixos do projeto: X = Largura, Y = Altura (vertical), Z = Comprimento/Profundidade.
/// </summary>
public static class TrocaCaixas
{
    /// <summary>Folga (mm) aceita em sobreposição, limites e contato; as medidas das caixas não são exatas.</summary>
    public const double ToleranciaMm = 1.0;

    private enum Falha { Nenhuma = 0, Tamanho, Colisao, Apoio, Dependentes }

    private sealed class Registro
    {
        public Falha Pior;
        public void Anota(Falha f) { if (f > Pior) Pior = f; }
    }

    private readonly record struct Bloco(double X, double Y, double Z, double L, double A, double P)
    {
        public double XFim => X + L;
        public double YFim => Y + A;
        public double ZFim => Z + P;
    }

    /// <summary>Todas as caixas com as quais <paramref name="saindo"/> pode ser comparada, as que cabem primeiro.</summary>
    public static List<CandidatoTroca> Candidatos(
        Prateleira origem,
        CaixaArrumada saindo,
        IEnumerable<Prateleira> prateleiras,
        IEnumerable<Caixa> livres,
        double minApoio = 0.65,
        double tolerancia = ToleranciaMm)
    {
        var lista = new List<CandidatoTroca>();
        foreach (var prateleira in prateleiras)
        {
            // Trocar duas caixas dentro da área "sem prateleira" não muda nada.
            if (ReferenceEquals(prateleira, origem) && origem.SemLimite)
                continue;
            foreach (var caixa in prateleira.Caixas)
            {
                if (ReferenceEquals(prateleira, origem) && caixa.Nome == saindo.Nome)
                    continue;
                var avaliacao = Avaliar(origem, saindo, prateleira, caixa, null, minApoio, tolerancia);
                lista.Add(new CandidatoTroca(caixa.Nome, prateleira, caixa, null, avaliacao));
            }
        }
        foreach (var livre in livres)
        {
            var avaliacao = Avaliar(origem, saindo, null, null, livre, minApoio, tolerancia);
            lista.Add(new CandidatoTroca(livre.Nome, null, null, livre, avaliacao));
        }
        return lista
            .OrderByDescending(c => c.Avaliacao.Possivel)
            .ThenBy(c => c.Nome, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Avalia a troca de <paramref name="saindo"/> (em <paramref name="origem"/>) por outra caixa, sem alterar nada.</summary>
    public static ResultadoTroca Avaliar(
        Prateleira origem,
        CaixaArrumada saindo,
        Prateleira? destino,
        CaixaArrumada? entrandoDeDestino,
        Caixa? entrandoLivre,
        double minApoio = 0.65,
        double tolerancia = ToleranciaMm)
    {
        if (entrandoDeDestino is null && entrandoLivre is null)
            throw new ArgumentException("Informe a caixa que vai entrar.");
        if (entrandoDeDestino is not null && destino is null)
            throw new ArgumentException("Informe a prateleira da caixa que vai entrar.");

        // Caixa que vem de fora: só o lugar da que sai precisa servir.
        if (entrandoLivre is not null)
        {
            if (origem.SemLimite)
                return new ResultadoTroca(true, "Cabe.", Substitui(origem, saindo, entrandoLivre));
            if (!TentarSubstituir(origem, new[] { (saindo, entrandoLivre) }, minApoio, tolerancia, out var nova, out var falha))
                return Nao(entrandoLivre.Nome, saindo.Nome, falha);
            return new ResultadoTroca(true, "Cabe.", nova);
        }

        var entrando = entrandoDeDestino!;

        // Mesma prateleira: as duas posições se influenciam, então são procuradas juntas.
        if (ReferenceEquals(origem, destino))
        {
            if (origem.SemLimite)
                return new ResultadoTroca(false, "As duas já estão na área sem prateleira.");
            if (!TentarSubstituir(origem, new[] { (saindo, (Caixa)entrando), (entrando, (Caixa)saindo) }, minApoio, tolerancia, out var nova, out var falha))
                return Nao(entrando.Nome, saindo.Nome, falha, " (ou a outra no lugar dela)");
            return new ResultadoTroca(true, "Cabe nos dois lugares.", nova);
        }

        // Na área "sem prateleira" não há limite: qualquer caixa cabe.
        List<CaixaArrumada> novaOrigem, novaDestino;
        if (origem.SemLimite)
            novaOrigem = Substitui(origem, saindo, entrando);
        else if (!TentarSubstituir(origem, new[] { (saindo, (Caixa)entrando) }, minApoio, tolerancia, out novaOrigem, out var f1))
            return Nao(entrando.Nome, saindo.Nome, f1);
        if (destino!.SemLimite)
            novaDestino = Substitui(destino, entrando, saindo);
        else if (!TentarSubstituir(destino, new[] { (entrando, (Caixa)saindo) }, minApoio, tolerancia, out novaDestino, out var f2))
            return Nao(saindo.Nome, entrando.Nome, f2);
        return new ResultadoTroca(true, "Cabe nos dois lugares.", novaOrigem, novaDestino);
    }

    private static List<CaixaArrumada> Substitui(Prateleira prateleira, CaixaArrumada saindo, Caixa entrando) =>
        prateleira.Caixas.Select(c => c.Nome == saindo.Nome ? SemPrateleira.Nova(entrando) : c).ToList();

    /// <summary>Grava a troca avaliada nas prateleiras.</summary>
    public static void Aplicar(ResultadoTroca resultado, Prateleira origem, Prateleira? destino)
    {
        if (!resultado.Possivel || resultado.NovaOrigem is null)
            throw new InvalidOperationException("Essa troca não é possível.");
        origem.SubstituiCaixas(resultado.NovaOrigem);
        if (origem.SemLimite)
            SemPrateleira.Reorganizar(origem);
        if (resultado.NovaDestino is not null && destino is not null)
        {
            destino.SubstituiCaixas(resultado.NovaDestino);
            if (destino.SemLimite)
                SemPrateleira.Reorganizar(destino);
        }
    }

    private static ResultadoTroca Nao(string entra, string sai, Falha falha, string complemento = "")
    {
        var texto = falha switch
        {
            Falha.Tamanho => "é grande demais para o lugar de",
            Falha.Colisao => "bateria nas vizinhas no lugar de",
            Falha.Apoio => "ficaria sem apoio suficiente no lugar de",
            Falha.Dependentes => "deixaria outra caixa sem apoio no lugar de",
            _ => "não cabe no lugar de"
        };
        return new ResultadoTroca(false, $"\"{entra}\" {texto} \"{sai}\"{complemento}.");
    }

    /// <summary>
    /// Substitui cada caixa de <paramref name="pares"/> (saindo -> entrando) dentro da prateleira.
    /// Procura rotação e posição de cada uma que passem na validação final.
    /// </summary>
    private static bool TentarSubstituir(
        Prateleira prateleira,
        (CaixaArrumada Saindo, Caixa Entrando)[] pares,
        double minApoio,
        double tol,
        out List<CaixaArrumada> resultado,
        out Falha pior)
    {
        var antes = prateleira.Caixas.ToList();
        var nomesSaindo = pares.Select(p => p.Saindo.Nome).ToHashSet();
        var restantes = antes.Where(c => !nomesSaindo.Contains(c.Nome)).ToList();
        var blocosRestantes = restantes.Select(ParaBloco).ToList();
        var blocosAntes = antes.Select(ParaBloco).ToList();
        var registro = new Registro();
        var escolha = new Bloco[pares.Length];

        bool Procura(int i, List<Bloco> ocupados)
        {
            if (i == pares.Length)
                return ValidaFinal(prateleira, blocosRestantes, blocosAntes, pares, escolha, minApoio, tol, registro);

            var candidatas = Candidatas(prateleira, pares[i].Saindo, pares[i].Entrando, ocupados, tol, registro);
            foreach (var candidata in candidatas)
            {
                escolha[i] = candidata;
                ocupados.Add(candidata);
                if (Procura(i + 1, ocupados))
                    return true;
                ocupados.RemoveAt(ocupados.Count - 1);
            }
            return false;
        }

        if (!Procura(0, new List<Bloco>(blocosRestantes)))
        {
            resultado = new List<CaixaArrumada>();
            pior = registro.Pior == Falha.Nenhuma ? Falha.Tamanho : registro.Pior;
            return false;
        }

        resultado = new List<CaixaArrumada>(antes.Count);
        foreach (var caixa in antes)
        {
            var indice = Array.FindIndex(pares, p => p.Saindo.Nome == caixa.Nome);
            if (indice < 0)
            {
                resultado.Add(caixa);
                continue;
            }
            var b = escolha[indice];
            var entrando = pares[indice].Entrando;
            resultado.Add(new CaixaArrumada
            {
                Nome = entrando.Nome,
                Peso = entrando.Peso,
                X = Math.Round((decimal)b.X, 3),
                Y = Math.Round((decimal)b.Y, 3),
                Z = Math.Round((decimal)b.Z, 3),
                Largura = Math.Round((decimal)b.L, 3),
                Altura = Math.Round((decimal)b.A, 3),
                Comprimento = Math.Round((decimal)b.P, 3)
            });
        }
        pior = Falha.Nenhuma;
        return true;
    }

    /// <summary>Posições possíveis (limites e colisão) para a caixa no lugar de <paramref name="slot"/>, das mais naturais às menos.</summary>
    private static List<Bloco> Candidatas(Prateleira prateleira, CaixaArrumada slot, Caixa caixa, List<Bloco> ocupados, double tol, Registro registro)
    {
        double largura = (double)prateleira.Largura, altura = (double)prateleira.Altura, profundidade = (double)prateleira.Profundidade;
        var s = ParaBloco(slot);
        double d0 = (double)caixa.Largura, d1 = (double)caixa.Altura, d2 = (double)caixa.Comprimento;

        var orientacoes = new List<(double l, double a, double p)>(6);
        void Add(double l, double a, double p)
        {
            if (!orientacoes.Contains((l, a, p)))
                orientacoes.Add((l, a, p));
        }
        Add(d0, d1, d2); Add(d0, d2, d1); Add(d1, d0, d2); Add(d1, d2, d0); Add(d2, d0, d1); Add(d2, d1, d0);
        // Começa pela orientação mais parecida com a da caixa que sai.
        orientacoes.Sort((x, y) =>
            (Math.Abs(x.l - s.L) + Math.Abs(x.a - s.A) + Math.Abs(x.p - s.P))
            .CompareTo(Math.Abs(y.l - s.L) + Math.Abs(y.a - s.A) + Math.Abs(y.p - s.P)));

        var resultado = new List<Bloco>();
        foreach (var (l, a, p) in orientacoes)
        {
            if (l > largura + tol || a > altura + tol || p > profundidade + tol)
            {
                registro.Anota(Falha.Tamanho);
                continue;
            }
            foreach (var x in Posicoes(s.X, s.L, l, largura))
            {
                foreach (var z in Posicoes(s.Z, s.P, p, profundidade))
                {
                    var alturas = new List<double> { s.Y };
                    var repouso = Repouso(x, z, l, p, s.Y, ocupados, tol);
                    if (Math.Abs(repouso - s.Y) > tol)
                        alturas.Add(repouso);

                    foreach (var y in alturas)
                    {
                        if (y + a > altura + tol)
                        {
                            registro.Anota(Falha.Tamanho);
                            continue;
                        }
                        var bloco = new Bloco(x, y, z, l, a, p);
                        if (ocupados.Any(o => Colide(bloco, o, tol)))
                        {
                            registro.Anota(Falha.Colisao);
                            continue;
                        }
                        resultado.Add(bloco);
                    }
                }
            }
        }
        return resultado;
    }

    // Encosta no canto inicial do espaço antigo, centraliza ou encosta no canto final.
    private static IEnumerable<double> Posicoes(double inicio, double tamanhoAntigo, double tamanhoNovo, double limite)
    {
        var maximo = Math.Max(0, limite - tamanhoNovo);
        var vistos = new List<double>(3);
        foreach (var v in new[] { inicio, inicio + (tamanhoAntigo - tamanhoNovo) / 2, inicio + tamanhoAntigo - tamanhoNovo })
        {
            var c = Math.Min(Math.Max(v, 0), maximo);
            if (vistos.Any(x => Math.Abs(x - c) < 1e-9))
                continue;
            vistos.Add(c);
            yield return c;
        }
    }

    // Topo mais alto sob a base, ignorando o que está no nível do espaço antigo ou acima (outras caixas apoiadas nele).
    private static double Repouso(double x, double z, double l, double p, double baseAntiga, List<Bloco> ocupados, double tol)
    {
        var y = 0.0;
        foreach (var o in ocupados)
        {
            if (o.YFim > baseAntiga + tol || o.YFim <= y)
                continue;
            if (Math.Min(x + l, o.XFim) - Math.Max(x, o.X) > tol &&
                Math.Min(z + p, o.ZFim) - Math.Max(z, o.Z) > tol)
                y = o.YFim;
        }
        return y;
    }

    private static bool Colide(Bloco a, Bloco b, double tol) =>
        Math.Min(a.XFim, b.XFim) - Math.Max(a.X, b.X) > tol &&
        Math.Min(a.YFim, b.YFim) - Math.Max(a.Y, b.Y) > tol &&
        Math.Min(a.ZFim, b.ZFim) - Math.Max(a.Z, b.Z) > tol;

    private static bool ValidaFinal(
        Prateleira prateleira,
        List<Bloco> restantes,
        List<Bloco> antes,
        (CaixaArrumada Saindo, Caixa Entrando)[] pares,
        Bloco[] novas,
        double minApoio,
        double tol,
        Registro registro)
    {
        var depois = new List<Bloco>(restantes);
        depois.AddRange(novas);

        // Áreas mexidas: onde estavam as caixas que saem e onde ficam as que entram.
        var mexidas = pares.Select(p => ParaBloco(p.Saindo)).Concat(novas).ToList();
        var nivel = mexidas.Min(m => m.YFim);

        foreach (var nova in novas)
        {
            if (!ApoioOk(nova, depois, minApoio, tol))
            {
                registro.Anota(Falha.Apoio);
                return false;
            }
        }

        // Quem estava apoiado na caixa que saiu (ou vai ficar sobre a nova) continua precisando de apoio.
        foreach (var c in restantes)
        {
            if (c.Y <= tol || c.Y < nivel - tol)
                continue;
            if (!mexidas.Any(m =>
                    Math.Min(c.XFim, m.XFim) - Math.Max(c.X, m.X) > tol &&
                    Math.Min(c.ZFim, m.ZFim) - Math.Max(c.Z, m.Z) > tol))
                continue;
            // Se já estava sem apoio antes, a troca não piora nada.
            if (!ApoioOk(c, antes, minApoio, tol))
                continue;
            if (!ApoioOk(c, depois, minApoio, tol))
            {
                registro.Anota(Falha.Dependentes);
                return false;
            }
        }
        return true;
    }

    /// <summary>Área de contato mínima e centro de massa sobre a região apoiada (mesma regra do Posicionador).</summary>
    private static bool ApoioOk(Bloco b, List<Bloco> outros, double minApoio, double tol)
    {
        if (b.Y <= tol)
            return true; // chão da prateleira

        double area = 0, minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
        foreach (var o in outros)
        {
            if (o.Equals(b) || Math.Abs(o.YFim - b.Y) > tol)
                continue;
            var x0 = Math.Max(b.X, o.X);
            var x1 = Math.Min(b.XFim, o.XFim);
            var z0 = Math.Max(b.Z, o.Z);
            var z1 = Math.Min(b.ZFim, o.ZFim);
            if (x1 - x0 <= 0 || z1 - z0 <= 0)
                continue;
            area += (x1 - x0) * (z1 - z0);
            minX = Math.Min(minX, x0); maxX = Math.Max(maxX, x1);
            minZ = Math.Min(minZ, z0); maxZ = Math.Max(maxZ, z1);
        }
        if (area <= 0 || area + 1e-9 < minApoio * b.L * b.P)
            return false;
        var cx = b.X + b.L / 2;
        var cz = b.Z + b.P / 2;
        return cx >= minX - 1e-9 && cx <= maxX + 1e-9 && cz >= minZ - 1e-9 && cz <= maxZ + 1e-9;
    }

    private static Bloco ParaBloco(CaixaArrumada c) =>
        new((double)c.X, (double)c.Y, (double)c.Z, (double)c.Largura, (double)c.Altura, (double)c.Comprimento);
}
