using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Gravidade;
using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.SolucaoCaixa;

/// <summary>
/// Empacotador que respeita a gravidade desde a construção: toda caixa pousa sobre o chão ou sobre outras caixas
/// (área de apoio mínima e centro de massa sobre o apoio), nunca fica "flutuando".
/// Testa várias combinações de ordenação das caixas x estratégia de posicionamento x preferência de orientação
/// (e, opcionalmente, ordens aleatórias reproduzíveis) e devolve a que acomoda mais volume.
/// </summary>
internal class SolucaoOrganizadorEstavel : ISolucaoOrganizador, ISolucaoComGravidade
{
    private enum Ordenacao { Volume, MaiorFace, MaiorDimensao, MenorDimensao }

    private readonly int tentativasAleatorias;
    private readonly double minApoio;
    private readonly bool rapido;
    private readonly ModoCandidatos modo;

    public string Nome { get; }

    /// <param name="rapido">Testa só as 4 combinações que mais costumam vencer (cerca de 9x menos trabalho).
    /// Por padrão liga no navegador (Blazor WebAssembly), que é bem mais lento e tem uma única thread.</param>
    /// <param name="modo">Como as posições candidatas são geradas (completo ou só pontos extremos).</param>
    public SolucaoOrganizadorEstavel(string nome, int tentativasAleatorias = 0, double minApoio = 0.65, bool? rapido = null,
        ModoCandidatos modo = ModoCandidatos.Automatico)
    {
        this.modo = modo;
        Nome = nome;
        this.tentativasAleatorias = tentativasAleatorias;
        this.minApoio = minApoio;
        this.rapido = rapido ?? OperatingSystem.IsBrowser();
    }

    public ResultadoOrganizacao Arrumar(IEnumerable<Caixa> caixas, Prateleira prateleira)
    {
        var todas = caixas.Where(c => c.Largura > 0 && c.Altura > 0 && c.Comprimento > 0).ToList();
        var estrategias = Enum.GetValues<OrdemEixos>()
            .SelectMany(e => Enum.GetValues<PreferenciaOrientacao>().Select(o => new Estrategia(e, o)))
            .ToList();

        var tarefas = new List<(List<Caixa> ordem, Estrategia estrategia)>();
        if (rapido)
        {
            // Combinações que mais venceram em testes com coleções reais (todas preferem caixas em pé).
            var porVolume = Ordenar(todas, Ordenacao.Volume);
            tarefas.Add((porVolume, new Estrategia(OrdemEixos.YZX, PreferenciaOrientacao.MenorBase)));
            tarefas.Add((porVolume, new Estrategia(OrdemEixos.YXZ, PreferenciaOrientacao.MenorBase)));
            tarefas.Add((porVolume, new Estrategia(OrdemEixos.ZYX, PreferenciaOrientacao.MenorBase)));
            tarefas.Add((Ordenar(todas, Ordenacao.MaiorDimensao), new Estrategia(OrdemEixos.YZX, PreferenciaOrientacao.MenorBase)));
        }
        else
        {
            foreach (var ordenacao in Enum.GetValues<Ordenacao>())
            {
                var ordem = Ordenar(todas, ordenacao);
                foreach (var estrategia in estrategias)
                    tarefas.Add((ordem, estrategia));
            }
        }

        // Semente fixa: o mesmo conjunto de caixas sempre dá o mesmo resultado.
        var rnd = new Random(20240601);
        for (var i = 0; i < tentativasAleatorias; i++)
        {
            var ordem = todas
                .Select(c => (caixa: c, chave: (double)c.Volume * (0.6 + 0.8 * rnd.NextDouble())))
                .OrderByDescending(t => t.chave)
                .Select(t => t.caixa)
                .ToList();
            tarefas.Add((ordem, estrategias[rnd.Next(estrategias.Count)]));
        }

        var resultados = new Posicionador[tarefas.Count];
        Parallel.For(0, tarefas.Count, i => resultados[i] = Empacotar(prateleira, tarefas[i].ordem, tarefas[i].estrategia));

        // Percorre em ordem fixa para o desempate ser determinístico.
        Posicionador? melhor = null;
        foreach (var candidato in resultados)
        {
            if (melhor is null
                || candidato.VolumeUsado > melhor.VolumeUsado + 1e-6
                || (Math.Abs(candidato.VolumeUsado - melhor.VolumeUsado) <= 1e-6 && candidato.AlturaTopo < melhor.AlturaTopo))
                melhor = candidato;
        }

        var arrumada = melhor?.ParaPrateleira() ?? new Posicionador(prateleira, minApoio).ParaPrateleira();
        return new ResultadoOrganizacao(Nome, new[] { arrumada }, Enumerable.Empty<Caixa>());
    }

    private Posicionador Empacotar(Prateleira prateleira, List<Caixa> ordem, Estrategia estrategia)
    {
        var posicionador = new Posicionador(prateleira, minApoio) { Modo = modo };
        var pendentes = new List<Caixa>(ordem);
        // Uma caixa recusada pode passar a ter apoio depois que outras forem colocadas, então repete algumas passadas.
        for (var passada = 0; passada < 2; passada++)
        {
            var mudou = false;
            for (var i = 0; i < pendentes.Count;)
            {
                if (posicionador.TentarInserir(pendentes[i], estrategia))
                {
                    pendentes.RemoveAt(i);
                    mudou = true;
                }
                else
                    i++;
            }
            if (!mudou)
                break;
        }
        return posicionador;
    }

    private static List<Caixa> Ordenar(List<Caixa> caixas, Ordenacao ordenacao)
    {
        static decimal[] Dims(Caixa c) => new[] { c.Largura, c.Altura, c.Comprimento }.OrderBy(d => d).ToArray();
        return ordenacao switch
        {
            Ordenacao.Volume => caixas.OrderByDescending(c => c.Volume).ToList(),
            // maior face = produto das duas maiores dimensões (base da caixa deitada)
            Ordenacao.MaiorFace => caixas.OrderByDescending(c => { var d = Dims(c); return d[1] * d[2]; }).ThenByDescending(c => c.Volume).ToList(),
            Ordenacao.MaiorDimensao => caixas.OrderByDescending(c => Dims(c)[2]).ThenByDescending(c => c.Volume).ToList(),
            _ => caixas.OrderByDescending(c => Dims(c)[0]).ThenByDescending(c => c.Volume).ToList()
        };
    }
}
