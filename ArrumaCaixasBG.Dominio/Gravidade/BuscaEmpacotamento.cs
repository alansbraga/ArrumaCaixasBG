using System.Diagnostics;

namespace ArrumaCaixasBG.Dominio.Gravidade;

/// <summary>
/// Busca local (recozimento simulado) sobre o empacotamento de uma prateleira.
/// Cada solução é uma ordem das caixas, uma rotação preferida por caixa e uma estratégia de posicionamento;
/// o "decodificador" é o <see cref="Empacotador"/>, que garante gravidade e apoio. Os vizinhos trocam caixas de
/// lugar na ordem, promovem uma caixa que ficou de fora, giram caixas e mudam a estratégia.
/// Caixas idênticas (mesmas medidas) formam um grupo: trocar duas delas não muda nada, então é evitado, e o
/// grupo todo pode ser movido de uma vez (monta fileiras de caixas iguais).
/// </summary>
public sealed class BuscaEmpacotamento
{
    private sealed class Solucao
    {
        public int[] Ordem = Array.Empty<int>();
        public sbyte[] Genes = Array.Empty<sbyte>();
        public int Estrategia;
        public bool[] Colocadas = Array.Empty<bool>();
        public sbyte[] Escolhidas = Array.Empty<sbyte>();
        public double Nota;

        public Solucao Clonar() => new()
        {
            Ordem = (int[])Ordem.Clone(),
            Genes = (sbyte[])Genes.Clone(),
            Estrategia = Estrategia,
            Colocadas = Colocadas,
            Escolhidas = Escolhidas,
            Nota = Nota
        };
    }

    private readonly Prateleira prateleira;
    private readonly Caixa[] caixas;
    private readonly (double a, double b, double c)[] medidas;
    private readonly int[] grupo;
    private readonly int[][] membrosDoGrupo;
    private readonly double minApoio;
    private readonly Estrategia[] estrategias;

    public BuscaEmpacotamento(Prateleira prateleira, IEnumerable<Caixa> caixas, double minApoio, RestricaoOrientacao restricao)
    {
        this.prateleira = prateleira;
        this.caixas = caixas.Where(c => c.Largura > 0 && c.Altura > 0 && c.Comprimento > 0).ToArray();
        this.minApoio = minApoio;
        medidas = this.caixas.Select(Empacotador.MedidasOrdenadas).ToArray();
        // As 12 combinações da varredura do "Estável"; as quatro primeiras são as que mais costumam vencer.
        estrategias = new[] { PreferenciaOrientacao.MenorBase, PreferenciaOrientacao.MenorTopo, PreferenciaOrientacao.MaiorBase }
            .SelectMany(o => new[] { OrdemEixos.YZX, OrdemEixos.YXZ, OrdemEixos.ZYX, OrdemEixos.Contato }.Select(e => new Estrategia(e, o, restricao)))
            .ToArray();

        var ids = new Dictionary<(decimal, decimal, decimal), int>();
        grupo = new int[this.caixas.Length];
        for (var i = 0; i < this.caixas.Length; i++)
        {
            var c = this.caixas[i];
            var chave = (c.Largura, c.Altura, c.Comprimento);
            if (!ids.TryGetValue(chave, out var id))
                ids[chave] = id = ids.Count;
            grupo[i] = id;
        }
        membrosDoGrupo = Enumerable.Range(0, ids.Count)
            .Select(g => Enumerable.Range(0, this.caixas.Length).Where(i => grupo[i] == g).ToArray())
            .ToArray();
    }

    public int QuantidadeCaixas => caixas.Length;

    /// <summary>Resultado da busca: a prateleira montada e o que sobrou.</summary>
    public sealed record Resultado(Posicionador Posicionador, IReadOnlyList<Caixa> Sobras, int Iteracoes);

    /// <param name="maximoIteracoes">Quantos vizinhos avaliar, no máximo (o resultado é reproduzível com a mesma semente).</param>
    /// <param name="tempoMaximoMs">Limite de tempo de relógio, como segurança (pode cortar antes das iterações).</param>
    /// <param name="ceder">Devolve o controle à interface de vez em quando (navegador, thread única).</param>
    public async Task<Resultado> ExecutarAsync(int semente, int maximoIteracoes, int tempoMaximoMs,
        CancellationToken cancellationToken, bool ceder)
    {
        var relogio = Stopwatch.StartNew();
        var rnd = new Random(semente);
        var n = caixas.Length;
        if (n == 0)
            return new Resultado(new Posicionador(prateleira, minApoio), Array.Empty<Caixa>(), 0);

        var melhor = Sementes();
        // A partir daqui cada caixa já testa primeiro a rotação que a melhor semente escolheu (6x menos trabalho);
        // a busca ainda pode trocá-la, ou voltar a deixar livre (-1), ao mutar.
        for (var i = 0; i < n; i++)
            melhor.Genes[i] = melhor.Colocadas[i] ? melhor.Escolhidas[i] : (sbyte)-1;
        Avaliar(melhor, ModoCandidatos.Automatico);
        var atual = melhor.Clonar();
        var volumeMedio = Enumerable.Range(0, n).Where(i => melhor.Colocadas[i]).Select(i => (double)caixas[i].Volume).DefaultIfEmpty(1).Average();
        var temperaturaInicial = volumeMedio * 0.12;

        var iteracoes = 0;
        while (iteracoes < maximoIteracoes && relogio.ElapsedMilliseconds < tempoMaximoMs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ceder)
                await Cessao.CederSeNecessario();

            var progresso = Math.Max((double)iteracoes / maximoIteracoes, (double)relogio.ElapsedMilliseconds / tempoMaximoMs);
            var temperatura = temperaturaInicial * Math.Max(0, 1 - progresso);
            iteracoes++;

            var vizinha = Vizinha(atual, rnd);
            Avaliar(vizinha, ModoCandidatos.Automatico);
            var delta = vizinha.Nota - atual.Nota;
            if (delta >= 0 || (temperatura > 0 && rnd.NextDouble() < Math.Exp(delta / temperatura)))
            {
                atual = vizinha;
                if (atual.Nota > melhor.Nota + 1e-9)
                    melhor = atual.Clonar();
            }
        }

        return Finalizar(melhor, iteracoes);
    }

    // Decodifica e guarda a nota (volume usado; desempata por mais caixas e menor altura do topo).
    private Posicionador Avaliar(Solucao s, ModoCandidatos modo)
    {
        var colocadas = new bool[caixas.Length];
        var escolhidas = new sbyte[caixas.Length];
        var pos = Empacotador.Empacotar(prateleira, caixas, s.Ordem, s.Genes, estrategias[s.Estrategia], minApoio, modo,
            passadas: 2, colocadas: colocadas, medidas: medidas, escolhidas: escolhidas);
        s.Colocadas = colocadas;
        s.Escolhidas = escolhidas;
        s.Nota = Nota(pos);
        return pos;
    }

    private static double Nota(Posicionador pos) => pos.VolumeUsado + pos.Quantidade - pos.AlturaTopo * 1e-3;

    private Solucao Sementes()
    {
        var n = caixas.Length;
        var indices = Enumerable.Range(0, n).ToArray();
        double Vol(int i) => (double)caixas[i].Volume;

        // As mesmas quatro ordens do "Estável" (assim a busca nunca começa abaixo dele) e mais a de grupos iguais.
        var ordens = new List<int[]>
        {
            indices.OrderByDescending(Vol).ToArray(),
            indices.OrderByDescending(i => medidas[i].b * medidas[i].c).ThenByDescending(Vol).ToArray(),
            indices.OrderByDescending(i => medidas[i].c).ThenByDescending(Vol).ToArray(),
            indices.OrderByDescending(i => medidas[i].a).ThenByDescending(Vol).ToArray(),
            // grupos de caixas iguais juntos, os de maior volume total primeiro
            indices.OrderByDescending(i => membrosDoGrupo[grupo[i]].Sum(Vol)).ThenBy(i => grupo[i]).ThenByDescending(Vol).ToArray()
        };

        Solucao? melhor = null;
        foreach (var ordem in ordens)
            for (var e = 0; e < estrategias.Length; e++)
            {
                var s = new Solucao { Ordem = ordem, Genes = Enumerable.Repeat((sbyte)-1, n).ToArray(), Estrategia = e };
                Avaliar(s, ModoCandidatos.Automatico);
                if (melhor is null || s.Nota > melhor.Nota)
                    melhor = s;
            }
        return melhor!;
    }

    private Solucao Vizinha(Solucao atual, Random rnd)
    {
        var v = atual.Clonar();
        var n = caixas.Length;
        if (n < 2)
            return v;
        var ordem = v.Ordem;
        var r = rnd.NextDouble();

        if (r < 0.35)
        {
            // Promove uma caixa que ficou de fora para uma posição mais cedo na ordem.
            var fora = Enumerable.Range(0, n).Where(p => !atual.Colocadas[ordem[p]]).ToArray();
            if (fora.Length > 0)
            {
                var de = fora[rnd.Next(fora.Length)];
                if (de > 0)
                {
                    Mover(ordem, de, rnd.Next(de));
                    return v;
                }
            }
            r = 0.4;
        }

        if (r < 0.55)
        {
            for (var tentativa = 0; tentativa < 8; tentativa++)
            {
                var i = rnd.Next(n);
                var j = rnd.Next(n);
                if (grupo[ordem[i]] == grupo[ordem[j]])
                    continue;
                (ordem[i], ordem[j]) = (ordem[j], ordem[i]);
                break;
            }
        }
        else if (r < 0.70)
        {
            Mover(ordem, rnd.Next(n), rnd.Next(n));
        }
        else if (r < 0.85)
        {
            // Rotação preferida de uma caixa (de preferência uma que foi colocada).
            var colocadas = Enumerable.Range(0, n).Where(i => atual.Colocadas[i]).ToArray();
            var caixa = colocadas.Length > 0 && rnd.NextDouble() < 0.8 ? colocadas[rnd.Next(colocadas.Length)] : rnd.Next(n);
            v.Genes[caixa] = (sbyte)rnd.Next(-1, 6);
        }
        else if (r < 0.93)
        {
            // Move o grupo inteiro de caixas iguais para outra posição, mantendo-as juntas.
            var membros = membrosDoGrupo[grupo[ordem[rnd.Next(n)]]];
            if (membros.Length > 1)
            {
                var conjunto = membros.ToHashSet();
                var resto = ordem.Where(i => !conjunto.Contains(i)).ToList();
                var ordenados = ordem.Where(conjunto.Contains).ToArray();
                var destino = rnd.Next(resto.Count + 1);
                resto.InsertRange(destino, ordenados);
                Array.Copy(resto.ToArray(), ordem, n);
            }
        }
        else
        {
            v.Estrategia = rnd.Next(estrategias.Length);
        }
        return v;
    }

    private static void Mover(int[] ordem, int de, int para)
    {
        if (de == para) return;
        var valor = ordem[de];
        if (de < para)
            Array.Copy(ordem, de + 1, ordem, de, para - de);
        else
            Array.Copy(ordem, para, ordem, para + 1, de - para);
        ordem[para] = valor;
    }

    private Resultado Finalizar(Solucao melhor, int iteracoes)
    {
        // O decodificador rápido pode ter perdido alguma posição que a busca completa acha: testa as duas.
        var pos = Empacotador.Empacotar(prateleira, caixas, melhor.Ordem, melhor.Genes, estrategias[melhor.Estrategia],
            minApoio, ModoCandidatos.Automatico, 2, null, medidas);
        var completo = Empacotador.Empacotar(prateleira, caixas, melhor.Ordem, melhor.Genes, estrategias[melhor.Estrategia],
            minApoio, ModoCandidatos.Completo, 2, null, medidas);
        if (Nota(completo) > Nota(pos) + 1e-9)
            pos = completo;

        // Junta o vazio e tenta encaixar o que sobrou nos espaços que a compactação liberou.
        pos.Compactar();
        var sobras = caixas.Where(c => !pos.Contem(c)).OrderByDescending(c => c.Volume).ToList();
        var restricao = estrategias[0].Restricao;
        var preencher = new[]
        {
            new Estrategia(OrdemEixos.Contato, PreferenciaOrientacao.MenorBase, restricao),
            new Estrategia(OrdemEixos.YZX, PreferenciaOrientacao.MenorTopo, restricao)
        };
        for (var passada = 0; passada < 2; passada++)
        {
            var mudou = false;
            for (var i = 0; i < sobras.Count;)
            {
                if (preencher.Any(e => pos.TentarInserir(sobras[i], e)))
                {
                    sobras.RemoveAt(i);
                    mudou = true;
                }
                else
                    i++;
            }
            if (!mudou) break;
        }
        return new Resultado(pos, sobras, iteracoes);
    }
}
