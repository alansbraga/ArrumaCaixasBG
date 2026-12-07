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
    private readonly OrdemEixos[] eixos;
    private readonly bool incluirContato;
    private readonly bool melhorEncaixe;
    private readonly ConfiguracaoOrganizacao? configuracao;

    public string Nome { get; }

    /// <param name="rapido">Testa só as combinações que mais costumam vencer (cerca de 9x menos trabalho).
    /// Por padrão liga no navegador (Blazor WebAssembly), que é bem mais lento e tem uma única thread.</param>
    /// <param name="modo">Como as posições candidatas são geradas (completo ou só pontos extremos).</param>
    /// <param name="incluirContato">Inclui as combinações que escolhem a posição pelo maior contato com paredes e vizinhas
    /// (na varredura completa e no modo rápido).</param>
    /// <param name="melhorEncaixe">Acrescenta uma tentativa que, a cada passo, escolhe a caixa que melhor encaixa
    /// em vez de seguir a ordem.</param>
    /// <param name="configuracao">Se informada, o apoio mínimo e a restrição de orientação vêm dela (valem na hora de arrumar).</param>
    public SolucaoOrganizadorEstavel(string nome, int tentativasAleatorias = 0, double minApoio = 0.65, bool? rapido = null,
        ModoCandidatos modo = ModoCandidatos.Automatico,
        bool incluirContato = true, bool melhorEncaixe = false, ConfiguracaoOrganizacao? configuracao = null)
    {
        Nome = nome;
        this.tentativasAleatorias = tentativasAleatorias;
        this.minApoio = minApoio;
        this.rapido = rapido ?? OperatingSystem.IsBrowser();
        this.modo = modo;
        this.incluirContato = incluirContato;
        eixos = incluirContato
            ? new[] { OrdemEixos.YZX, OrdemEixos.YXZ, OrdemEixos.ZYX, OrdemEixos.Contato }
            : new[] { OrdemEixos.YZX, OrdemEixos.YXZ, OrdemEixos.ZYX };
        this.melhorEncaixe = melhorEncaixe;
        this.configuracao = configuracao;
    }

    private double ApoioMinimo => configuracao?.MinApoio ?? minApoio;
    private RestricaoOrientacao Restricao => configuracao?.Orientacao ?? RestricaoOrientacao.Qualquer;

    private readonly record struct Tarefa(List<Caixa> Ordem, Estrategia Estrategia, bool Dinamica);

    public ResultadoOrganizacao Arrumar(IEnumerable<Caixa> caixas, Prateleira prateleira)
    {
        var apoio = ApoioMinimo;
        var restricao = Restricao;
        var todas = caixas.Where(c => c.Largura > 0 && c.Altura > 0 && c.Comprimento > 0).ToList();
        Estrategia E(OrdemEixos e, PreferenciaOrientacao o) => new(e, o, restricao);
        var estrategias = eixos
            .SelectMany(e => Enum.GetValues<PreferenciaOrientacao>().Select(o => E(e, o)))
            .ToList();

        var tarefas = new List<Tarefa>();
        if (rapido)
        {
            // Combinações que mais venceram em testes com coleções reais (todas preferem caixas em pé).
            var porVolume = Ordenar(todas, Ordenacao.Volume);
            var porMaior = Ordenar(todas, Ordenacao.MaiorDimensao);
            tarefas.Add(new(porVolume, E(OrdemEixos.YZX, PreferenciaOrientacao.MenorBase), false));
            tarefas.Add(new(porVolume, E(OrdemEixos.YXZ, PreferenciaOrientacao.MenorBase), false));
            tarefas.Add(new(porVolume, E(OrdemEixos.ZYX, PreferenciaOrientacao.MenorBase), false));
            tarefas.Add(new(porMaior, E(OrdemEixos.YZX, PreferenciaOrientacao.MenorBase), false));
            if (incluirContato)
                tarefas.Add(new(porVolume, E(OrdemEixos.Contato, PreferenciaOrientacao.MenorBase), false));
        }
        else
        {
            foreach (var ordenacao in Enum.GetValues<Ordenacao>())
            {
                var ordem = Ordenar(todas, ordenacao);
                foreach (var estrategia in estrategias)
                    tarefas.Add(new(ordem, estrategia, false));
            }
        }
        if (melhorEncaixe)
            tarefas.Add(new(Ordenar(todas, Ordenacao.Volume), E(OrdemEixos.Contato, PreferenciaOrientacao.MenorBase), true));

        // Semente fixa: o mesmo conjunto de caixas sempre dá o mesmo resultado.
        var rnd = new Random(20240601);
        for (var i = 0; i < tentativasAleatorias; i++)
        {
            var ordem = todas
                .Select(c => (caixa: c, chave: (double)c.Volume * (0.6 + 0.8 * rnd.NextDouble())))
                .OrderByDescending(t => t.chave)
                .Select(t => t.caixa)
                .ToList();
            tarefas.Add(new(ordem, estrategias[rnd.Next(estrategias.Count)], false));
        }

        var resultados = new Posicionador[tarefas.Count];
        Parallel.For(0, tarefas.Count, i => resultados[i] = Empacotar(prateleira, tarefas[i], apoio));

        // Percorre em ordem fixa para o desempate ser determinístico.
        Posicionador? melhor = null;
        foreach (var candidato in resultados)
        {
            if (melhor is null
                || candidato.VolumeUsado > melhor.VolumeUsado + 1e-6
                || (Math.Abs(candidato.VolumeUsado - melhor.VolumeUsado) <= 1e-6 && candidato.AlturaTopo < melhor.AlturaTopo))
                melhor = candidato;
        }

        var arrumada = melhor?.ParaPrateleira() ?? new Posicionador(prateleira, apoio).ParaPrateleira();
        return new ResultadoOrganizacao(Nome, new[] { arrumada }, Enumerable.Empty<Caixa>());
    }

    private Posicionador Empacotar(Prateleira prateleira, Tarefa tarefa, double apoio)
        => tarefa.Dinamica
            ? Empacotador.EmpacotarMelhorEncaixe(prateleira, tarefa.Ordem, tarefa.Estrategia, apoio, modo)
            : Empacotador.Empacotar(prateleira, tarefa.Ordem, tarefa.Estrategia, apoio, modo);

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
