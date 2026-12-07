namespace ArrumaCaixasBG.Dominio.Gravidade;

/// <summary>
/// Laços de empacotamento sobre o <see cref="Posicionador"/>: inserem as caixas de uma lista, na ordem dada,
/// e devolvem o estado final da prateleira.
/// </summary>
public static class Empacotador
{
    /// <summary>
    /// Lembra caixas que não couberam desde a última inserção. Uma caixa com todas as medidas (ordenadas) maiores
    /// ou iguais às de uma que já falhou também não cabe, então nem precisa ser testada.
    /// Só vale sem restrição de orientação.
    /// </summary>
    private sealed class Falhas
    {
        private readonly List<(double a, double b, double c)> lista = new();

        public bool Dominada((double a, double b, double c) d)
        {
            foreach (var f in lista)
                if (f.a <= d.a + 1e-9 && f.b <= d.b + 1e-9 && f.c <= d.c + 1e-9)
                    return true;
            return false;
        }

        public void Registrar((double a, double b, double c) d) => lista.Add(d);
        public void Limpar() => lista.Clear();
    }

    public static (double a, double b, double c) MedidasOrdenadas(Caixa c)
    {
        double x = (double)c.Largura, y = (double)c.Altura, z = (double)c.Comprimento;
        if (x > y) (x, y) = (y, x);
        if (y > z) (y, z) = (z, y);
        if (x > y) (x, y) = (y, x);
        return (x, y, z);
    }

    /// <summary>
    /// Insere as caixas na ordem dada. Uma caixa recusada pode passar a ter apoio depois que outras forem
    /// colocadas, então repete até <paramref name="passadas"/> vezes.
    /// </summary>
    /// <param name="ordem">Índices em <paramref name="caixas"/>, na ordem em que serão tentadas.</param>
    /// <param name="genes">Rotação preferida de cada caixa (índice em <paramref name="caixas"/>); -1 ou nulo = sem preferência.</param>
    /// <param name="colocadas">Se informado, recebe true nas posições das caixas colocadas.</param>
    /// <param name="escolhidas">Se informado, recebe a rotação usada por cada caixa colocada (aproveitável como <paramref name="genes"/>).</param>
    public static Posicionador Empacotar(Prateleira prateleira, IReadOnlyList<Caixa> caixas, IReadOnlyList<int> ordem,
        sbyte[]? genes, Estrategia estrategia, double minApoio, ModoCandidatos modo, int passadas = 2, bool[]? colocadas = null,
        (double a, double b, double c)[]? medidas = null, sbyte[]? escolhidas = null)
    {
        var pos = new Posicionador(prateleira, minApoio) { Modo = modo };
        var usaCache = estrategia.Restricao == RestricaoOrientacao.Qualquer;
        var cache = new Falhas();
        var pendentes = new List<int>(ordem);
        var menorVolume = double.MaxValue;
        foreach (var i in pendentes)
            menorVolume = Math.Min(menorVolume, (double)caixas[i].Volume);

        for (var passada = 0; passada < passadas; passada++)
        {
            var mudou = false;
            cache.Limpar();
            for (var k = 0; k < pendentes.Count;)
            {
                if (pos.VolumeLivre + 1e-6 < menorVolume)
                    break; // nada mais cabe, nem em volume
                var idx = pendentes[k];
                var caixa = caixas[idx];
                var med = medidas is null ? MedidasOrdenadas(caixa) : medidas[idx];
                if (usaCache && cache.Dominada(med))
                {
                    k++;
                    continue;
                }
                if (pos.Avaliar(caixa, estrategia, out var col, true, genes is null ? -1 : genes[idx]))
                {
                    pos.Inserir(caixa, col);
                    if (colocadas is not null) colocadas[idx] = true;
                    if (escolhidas is not null) escolhidas[idx] = (sbyte)pos.OrientacaoEscolhida;
                    pendentes.RemoveAt(k);
                    mudou = true;
                    cache.Limpar();
                }
                else
                {
                    if (usaCache) cache.Registrar(med);
                    k++;
                }
            }
            if (!mudou)
                break;
        }
        return pos;
    }

    /// <summary>Empacotamento com a lista de caixas já ordenada (sem genes).</summary>
    public static Posicionador Empacotar(Prateleira prateleira, IReadOnlyList<Caixa> ordem, Estrategia estrategia,
        double minApoio, ModoCandidatos modo, int passadas = 2)
        => Empacotar(prateleira, ordem, Enumerable.Range(0, ordem.Count).ToArray(), null, estrategia, minApoio, modo, passadas);

    /// <summary>
    /// Em cada passo avalia as primeiras <paramref name="janela"/> caixas pendentes e coloca a que melhor encaixa
    /// (maior contato com paredes e vizinhas; desempate pelo maior volume), em vez de seguir cegamente a ordem.
    /// Use com uma estratégia de <see cref="OrdemEixos.Contato"/>.
    /// </summary>
    public static Posicionador EmpacotarMelhorEncaixe(Prateleira prateleira, IReadOnlyList<Caixa> ordem, Estrategia estrategia,
        double minApoio, ModoCandidatos modo, int janela = 10)
    {
        var pos = new Posicionador(prateleira, minApoio) { Modo = modo };
        var usaCache = estrategia.Restricao == RestricaoOrientacao.Qualquer;
        var pendentes = ordem.ToList();
        var recusadas = new List<Caixa>();
        var cache = new Falhas();

        while (pendentes.Count > 0)
        {
            var melhorIdx = -1;
            Colocacao melhorCol = default;
            var melhorContato = -1.0;
            var avaliadas = 0;
            var recusadasAgora = new List<int>();

            for (var k = 0; k < pendentes.Count && avaliadas < janela; k++)
            {
                var caixa = pendentes[k];
                var med = MedidasOrdenadas(caixa);
                if (usaCache && cache.Dominada(med))
                {
                    recusadasAgora.Add(k);
                    continue;
                }
                avaliadas++;
                if (!pos.Avaliar(caixa, estrategia, out var col, out var contato))
                {
                    if (usaCache) cache.Registrar(med);
                    recusadasAgora.Add(k);
                    continue;
                }
                if (melhorIdx < 0 || contato > melhorContato + 1e-9 ||
                    (Math.Abs(contato - melhorContato) <= 1e-9 && caixa.Volume > pendentes[melhorIdx].Volume))
                {
                    melhorIdx = k;
                    melhorCol = col;
                    melhorContato = contato;
                }
            }

            if (melhorIdx >= 0)
            {
                pos.Inserir(pendentes[melhorIdx], melhorCol);
                pendentes.RemoveAt(melhorIdx);
                cache.Limpar();
                continue;
            }

            // Nenhuma da janela cabe: separa as recusadas e segue para as próximas.
            if (recusadasAgora.Count == 0)
                break;
            for (var r = recusadasAgora.Count - 1; r >= 0; r--)
            {
                recusadas.Add(pendentes[recusadasAgora[r]]);
                pendentes.RemoveAt(recusadasAgora[r]);
            }
        }

        // Uma recusada pode caber depois que outras foram colocadas: uma tentativa final, na ordem original.
        foreach (var caixa in recusadas.Concat(pendentes))
            pos.TentarInserir(caixa, estrategia);
        return pos;
    }
}
