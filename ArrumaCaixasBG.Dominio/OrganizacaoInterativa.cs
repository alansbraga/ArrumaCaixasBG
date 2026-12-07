using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.Dominio;

public class OrganizacaoInterativa : IOrganizacaoInterativa
{
    private readonly IRepositorioCaixas repositorioCaixas;
    private readonly IRepositorioPrateleiras repositorioPrateleiras;
    private readonly IEnumerable<ISolucaoOrganizador> solucoes;
    private readonly ConfiguracaoOrganizacao? configuracao;
    private readonly List<Caixa> caixas = new();
    private readonly List<Prateleira> prateleiras = new();

    private readonly List<Prateleira> organizadas = new();
    private readonly Dictionary<string, Caixa> originais = new();
    private readonly Dictionary<string, Prateleira> vazias = new();


    public OrganizacaoInterativa(
        IRepositorioCaixas repositorioCaixas,
        IRepositorioPrateleiras repositorioPrateleiras,
        IEnumerable<ISolucaoOrganizador> solucoes,
        ConfiguracaoOrganizacao? configuracao = null)
    {
        this.configuracao = configuracao;
        this.repositorioCaixas = repositorioCaixas;
        this.repositorioPrateleiras = repositorioPrateleiras;
        this.solucoes = solucoes;
    }
    public IEnumerable<Caixa> CaixasDisponiveis()
    {
        return caixas.ToArray();
    }

    public IEnumerable<Prateleira> PrateleirasVazias()
    {
        return prateleiras.ToArray();
    }

    public IEnumerable<ISolucaoOrganizador> SolucoesDisponiveis()
    {
        return solucoes.ToArray();
    }

    public IEnumerable<Prateleira> PrateleirasOrganizadas()
    {
        return organizadas.ToArray();
    }

    public void Iniciar()
    {
        caixas.Clear();
        caixas.AddRange(repositorioCaixas.LerTodos());
        // Guarda as caixas como vieram do arquivo (uma caixa guardada numa prateleira vem girada).
        originais.Clear();
        foreach (var caixa in caixas)
            originais.TryAdd(caixa.Nome, caixa);
        organizadas.Clear();
        vazias.Clear();
        prateleiras.Clear();
        prateleiras.AddRange(repositorioPrateleiras.LerTodos());

    }

    public void IniciarDeArquivo(IEnumerable<Prateleira> prateleirasDoArquivo)
    {
        caixas.Clear();
        originais.Clear();
        organizadas.Clear();
        vazias.Clear();
        prateleiras.Clear();

        foreach (var prateleira in prateleirasDoArquivo)
        {
            if (prateleira.SemLimite || prateleira.Nome == SemPrateleira.Nome)
            {
                foreach (var c in prateleira.Caixas)
                    AdicionaDisponivel(c);
            }
            else if (prateleira.Caixas.Any())
            {
                organizadas.Add(prateleira);
                foreach (var c in prateleira.Caixas)
                    originais.TryAdd(c.Nome, ComoCaixa(c));
            }
            else
                prateleiras.Add(prateleira);
        }
        prateleiras.Sort((a, b) => a.Ordem.CompareTo(b.Ordem));
    }

    private static Caixa ComoCaixa(Caixa c) => new()
    {
        Nome = c.Nome,
        Peso = c.Peso,
        Largura = c.Largura,
        Altura = c.Altura,
        Comprimento = c.Comprimento
    };

    private void AdicionaDisponivel(Caixa c)
    {
        if (caixas.Any(x => x.Nome == c.Nome))
            return;
        var caixa = ComoCaixa(c);
        caixas.Add(caixa);
        originais.TryAdd(caixa.Nome, caixa);
    }

    public void PreencherEspaco(Prateleira destino, Prateleira resultado, EspacoVazio espaco)
    {
        var organizada = organizadas.Single(p => p.Equals(destino));
        var novas = resultado.Caixas.Select(c => new CaixaArrumada
        {
            Nome = c.Nome,
            Peso = c.Peso,
            Largura = c.Largura,
            Altura = c.Altura,
            Comprimento = c.Comprimento,
            X = c.X + espaco.X,
            Y = c.Y + espaco.Y,
            Z = c.Z + espaco.Z
        }).ToList();
        foreach (var nova in novas)
            caixas.RemoveAll(c => c.Nome == nova.Nome);
        organizada.SubstituiCaixas(organizada.Caixas.Concat(novas));
    }

    // Roda os algoritmos numa só prateleira e devolve o melhor resultado: o que coloca mais volume de caixas.
    private async Task<Prateleira?> MelhorResultadoAsync(IReadOnlyCollection<ISolucaoOrganizador> solucoesLocal,
        Prateleira prateleira, IReadOnlyCollection<Caixa> caixasLocal, CancellationToken cancellationToken,
        NivelEsforco? esforco = null)
    {
        var resultados = await OrganizarAsync(solucoesLocal, new[] { prateleira }, caixasLocal, cancellationToken, null, esforco);
        cancellationToken.ThrowIfCancellationRequested();
        Prateleira? melhor = null;
        decimal melhorVolume = 0;
        var melhorQuantidade = 0;
        foreach (var p in resultados.SelectMany(r => r.Prateleiras))
        {
            var lista = p.Caixas.ToArray();
            if (lista.Length == 0)
                continue;
            var volume = lista.Sum(c => c.Volume);
            if (volume > melhorVolume || (volume == melhorVolume && lista.Length > melhorQuantidade))
            {
                melhor = p;
                melhorVolume = volume;
                melhorQuantidade = lista.Length;
            }
        }
        return melhor;
    }

    private static decimal VolumeCaixas(Prateleira p) => p.Caixas.Sum(c => c.Volume);

    public async Task<PlanoOrganizacao?> PlanejarTudoAsync(
        IEnumerable<ISolucaoOrganizador> solucoesLocal,
        IEnumerable<Prateleira> prateleirasLocal,
        IEnumerable<Caixa> caixasLocal,
        CancellationToken cancellationToken,
        IProgress<ProgressoOrganizacao>? progresso = null)
    {
        var sol = solucoesLocal.ToArray();
        var pr = prateleirasLocal.ToArray();
        var cx = caixasLocal.ToArray();
        if (sol.Length == 0 || pr.Length == 0 || cx.Length == 0)
            return null;

        // Algoritmos de busca (lentos) ficam para o refinamento; a exploração das estratégias usa os rápidos.
        var exploracao = sol.Where(x => x is not ISolucaoOrganizadorAsync).ToArray();
        if (exploracao.Length == 0)
            exploracao = sol;

        var total = 3 * pr.Length + pr.Length * (pr.Length + 1) / 2 + 2 * pr.Length;
        var feitos = 0;
        void Avancou(string descricao) =>
            progresso?.Report(new ProgressoOrganizacao(Math.Min(++feitos, total), total, descricao));
        progresso?.Report(new ProgressoOrganizacao(0, total, "Iniciando..."));

        var estrategias = new (string Nome, Prateleira[] Ordem, bool MelhorPrimeiro)[]
        {
            ("Prateleiras na ordem do arquivo", pr.OrderBy(p => p.Ordem).ToArray(), false),
            ("Maiores prateleiras primeiro", pr.OrderByDescending(p => p.Volume).ToArray(), false),
            ("Menores prateleiras primeiro", pr.OrderBy(p => p.Volume).ToArray(), false),
            ("Melhor aproveitamento primeiro", pr, true)
        };

        var planos = new List<PlanoOrganizacao>();
        foreach (var (nome, ordem, melhorPrimeiro) in estrategias)
        {
            var restantes = cx.ToList();
            var usadas = new List<Prateleira>();
            var pendentes = ordem.ToList();

            while (pendentes.Count > 0 && restantes.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var candidatas = melhorPrimeiro ? pendentes.ToList() : new List<Prateleira> { pendentes[0] };
                (Prateleira Original, Prateleira Arrumada)? escolhida = null;
                var melhorAproveitamento = -1m;
                var melhorQuantidade = 0;

                foreach (var original in candidatas)
                {
                    var arrumada = await MelhorResultadoAsync(exploracao, original, restantes, cancellationToken, NivelEsforco.Rapido);
                    Avancou($"{nome}: {original.Nome}");
                    if (arrumada is null)
                        continue;
                    var aproveitamento = original.Volume == 0 ? 0 : VolumeCaixas(arrumada) / original.Volume;
                    var quantidade = arrumada.Caixas.Count();
                    if (aproveitamento > melhorAproveitamento || (aproveitamento == melhorAproveitamento && quantidade > melhorQuantidade))
                    {
                        escolhida = (original, arrumada);
                        melhorAproveitamento = aproveitamento;
                        melhorQuantidade = quantidade;
                    }
                }

                if (escolhida is null)
                {
                    if (melhorPrimeiro)
                        break; // nenhuma prateleira que sobrou recebe mais nada
                    pendentes.RemoveAt(0); // nada coube nesta: tenta a próxima
                    continue;
                }

                var (usada, resultado) = escolhida.Value;
                usadas.Add(resultado);
                pendentes.Remove(usada);
                var nomes = resultado.Caixas.Select(c => c.Nome).ToHashSet();
                restantes.RemoveAll(c => nomes.Contains(c.Nome));
            }

            planos.Add(new PlanoOrganizacao(nome, usadas, cx.Length - restantes.Count, restantes.Count,
                usadas.Sum(VolumeCaixas), Array.Empty<string>()));
        }

        var melhor = planos
            .OrderByDescending(p => p.CaixasColocadas)
            .ThenByDescending(p => p.VolumeColocado)
            .First();
        if (melhor.CaixasColocadas == 0)
            return null;
        var comparacao = planos
            .Select(p => $"{p.Estrategia}: {p.CaixasColocadas} caixas em {p.Prateleiras.Count} prateleiras")
            .ToArray();

        var refinado = await RefinarPlanoAsync(melhor, sol, pr, cx, cancellationToken, Avancou);
        if (refinado.CaixasColocadas != melhor.CaixasColocadas || refinado.VolumeColocado != melhor.VolumeColocado)
            comparacao = comparacao.Append(
                $"Refinamento (cada prateleira refeita com as sobras): {refinado.CaixasColocadas} caixas em {refinado.Prateleiras.Count} prateleiras").ToArray();

        progresso?.Report(new ProgressoOrganizacao(total, total, "Concluído"));
        return refinado with { Comparacao = comparacao };
    }

    /// <summary>
    /// Melhora o plano refazendo cada prateleira usada com o que ela já tem mais as caixas que sobraram: se o
    /// resultado colocar mais caixas (ou o mesmo número com mais volume) ele substitui o anterior. Assim uma caixa
    /// que ficou de fora pode trocar de lugar com outra, e o que sai de uma prateleira volta para o conjunto.
    /// Na segunda rodada o esforço dos algoritmos de busca cai para o mínimo, para não demorar.
    /// </summary>
    private async Task<PlanoOrganizacao> RefinarPlanoAsync(PlanoOrganizacao plano, ISolucaoOrganizador[] sol,
        Prateleira[] pr, Caixa[] cx, CancellationToken cancellationToken, Action<string> avancou)
    {
        var porNome = new Dictionary<string, Caixa>();
        foreach (var c in cx)
            porNome.TryAdd(c.Nome, c);
        var usadas = plano.Prateleiras.ToList();
        var colocadas = usadas.SelectMany(p => p.Caixas.Select(c => c.Nome)).ToHashSet();
        var restantes = cx.Where(c => !colocadas.Contains(c.Nome)).ToList();
        var melhorou = false;

        for (var rodada = 0; rodada < 2 && restantes.Count > 0; rodada++)
        {
            var esforco = rodada == 0 ? (configuracao?.Esforco ?? NivelEsforco.Normal) : NivelEsforco.Rapido;
            var mudou = false;
            for (var i = 0; i < usadas.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var atual = usadas[i];
                var original = pr.FirstOrDefault(p => p.Nome == atual.Nome);
                avancou($"Refinando {atual.Nome}");
                if (original is null || restantes.Count == 0)
                    continue;

                var pool = restantes
                    .Concat(atual.Caixas.Select(c => porNome.GetValueOrDefault(c.Nome)).OfType<Caixa>())
                    .ToList();
                var novo = await MelhorResultadoAsync(sol, original, pool, cancellationToken, esforco);
                if (novo is null)
                    continue;

                var qtdAtual = atual.Caixas.Count();
                var qtdNova = novo.Caixas.Count();
                if (qtdNova < qtdAtual || (qtdNova == qtdAtual && VolumeCaixas(novo) <= VolumeCaixas(atual) + 1))
                    continue;

                usadas[i] = novo;
                var nomesNovos = novo.Caixas.Select(c => c.Nome).ToHashSet();
                restantes.RemoveAll(c => nomesNovos.Contains(c.Nome));
                foreach (var c in atual.Caixas)
                    if (!nomesNovos.Contains(c.Nome) && porNome.TryGetValue(c.Nome, out var original2)
                        && !restantes.Any(r => r.Nome == c.Nome))
                        restantes.Add(original2);
                mudou = melhorou = true;
            }
            if (!mudou)
                break;
        }

        if (!melhorou)
            return plano;
        return new PlanoOrganizacao(plano.Estrategia + " + refinamento", usadas, cx.Length - restantes.Count, restantes.Count,
            usadas.Sum(VolumeCaixas), plano.Comparacao);
    }

    public void AplicarPlano(PlanoOrganizacao plano)
    {
        foreach (var prateleira in plano.Prateleiras)
            UsarPrateleira(prateleira);
    }

    public async Task<ResumoMelhoria> MelhorarEspacosAsync(
        IEnumerable<ISolucaoOrganizador> solucoesLocal,
        CancellationToken cancellationToken,
        IProgress<ProgressoOrganizacao>? progresso = null)
    {
        const int MaximoRodadas = 5;
        const int MaximoPorPrateleira = 30;
        var sol = solucoesLocal.ToArray();
        var colocadas = 0;
        var preenchimentos = 0;
        var melhoradas = new List<string>();
        if (sol.Length == 0)
            return new ResumoMelhoria(0, melhoradas, 0);

        for (var rodada = 0; rodada < MaximoRodadas; rodada++)
        {
            var colocouNaRodada = false;
            var alvos = organizadas.Where(p => !p.SemLimite).ToArray();
            for (var i = 0; i < alvos.Length; i++)
            {
                var prateleira = alvos[i];
                for (var tentativa = 0; tentativa < MaximoPorPrateleira && caixas.Count > 0; tentativa++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    progresso?.Report(new ProgressoOrganizacao(i, alvos.Length,
                        $"Rodada {rodada + 1}: procurando espaço vazio em {prateleira.Nome}"));
                    var menorMedida = caixas.Min(c => Math.Min(c.Altura, Math.Min(c.Largura, c.Comprimento)));
                    var espaco = await EspacoVazio.BuscarMaiorAsync(prateleira, menorMedida, cancellationToken);
                    if (espaco is null)
                        break;

                    progresso?.Report(new ProgressoOrganizacao(i, alvos.Length,
                        $"Rodada {rodada + 1}: {prateleira.Nome}, espaço {espaco.Largura:0} x {espaco.Altura:0} x {espaco.Profundidade:0} mm"));
                    var virtual_ = espaco.CriaPrateleira($"Espaço em {prateleira.Nome}");
                    var melhor = await MelhorResultadoAsync(sol, virtual_, caixas.ToArray(), cancellationToken, NivelEsforco.Rapido);
                    if (melhor is null)
                        break; // o maior espaço não serve para nenhuma caixa: os menores também não

                    var quantidade = melhor.Caixas.Count();
                    PreencherEspaco(prateleira, melhor, espaco);
                    colocadas += quantidade;
                    preenchimentos++;
                    colocouNaRodada = true;
                    if (!melhoradas.Contains(prateleira.Nome))
                        melhoradas.Add(prateleira.Nome);
                }
            }
            if (!colocouNaRodada || caixas.Count == 0)
                break;
        }

        progresso?.Report(new ProgressoOrganizacao(1, 1, "Concluído"));
        return new ResumoMelhoria(colocadas, melhoradas, preenchimentos);
    }

    public bool ExcluirCaixa(string nome, bool definitivamente)
    {
        var prateleira = organizadas.FirstOrDefault(p => p.Caixas.Any(c => c.Nome == nome));
        if (prateleira is null)
            return false;
        prateleira.SubstituiCaixas(prateleira.Caixas.Where(c => c.Nome != nome));
        if (definitivamente)
        {
            originais.Remove(nome);
        }
        else if (originais.TryGetValue(nome, out var original) && !caixas.Any(c => c.Nome == nome))
        {
            caixas.Add(original);
        }
        return true;
    }

    public async Task<IEnumerable<ResultadoOrganizacao>> OrganizarAsync(
        IEnumerable<ISolucaoOrganizador> solucoesLocal,
        IEnumerable<Prateleira> prateleirasLocal,
        IEnumerable<Caixa> caixasLocal,
        CancellationToken cancellationToken,
        IProgress<ProgressoOrganizacao>? progresso = null,
        NivelEsforco? esforco = null)
    {
        var nivel = esforco ?? configuracao?.Esforco ?? NivelEsforco.Normal;
        var caixasArray = caixasLocal.ToArray();
        var trabalhos = (from p in prateleirasLocal.ToArray()
                         from s in solucoesLocal.ToArray()
                         select (prateleira: p, solucao: s)).ToList();
        var total = trabalhos.Count;
        var concluidos = 0;
        var resultados = new ResultadoOrganizacao?[total];
        progresso?.Report(new ProgressoOrganizacao(0, total, "Iniciando..."));

        if (OperatingSystem.IsBrowser())
        {
            // O navegador só tem uma thread: roda um trabalho por vez e devolve o controle
            // à tela entre eles para a barra de progresso (e o cancelamento) funcionarem.
            for (var i = 0; i < total && !cancellationToken.IsCancellationRequested; i++)
            {
                var (prateleira, solucao) = trabalhos[i];
                progresso?.Report(new ProgressoOrganizacao(concluidos, total, $"{prateleira.Nome} - {solucao.Nome}"));
                await Cessao.CederSeNecessario();
                resultados[i] = solucao is ISolucaoOrganizadorAsync busca
                    ? await busca.ArrumarAsync(caixasArray, prateleira, nivel, cancellationToken)
                    : solucao.Arrumar(caixasArray, prateleira);
                concluidos++;
            }
            progresso?.Report(new ProgressoOrganizacao(concluidos, total, "Concluído"));
        }
        else
        {
            var tarefas = trabalhos.Select((t, i) => Task.Run(async () =>
            {
                if (cancellationToken.IsCancellationRequested)
                    return;
                resultados[i] = t.solucao is ISolucaoOrganizadorAsync busca
                    ? await busca.ArrumarAsync(caixasArray, t.prateleira, nivel, cancellationToken)
                    : t.solucao.Arrumar(caixasArray, t.prateleira);
                var feitos = Interlocked.Increment(ref concluidos);
                progresso?.Report(new ProgressoOrganizacao(feitos, total, $"{t.prateleira.Nome} - {t.solucao.Nome}"));
            }));
            await Task.WhenAll(tarefas);
        }

        return resultados
            .Where(r => r.HasValue)
            .Select(r => r!.Value)
            .ToArray();
    }

    public void UsarPrateleira(Prateleira prateleira)
    {
        var organizada = prateleiras.Single(p => p.Equals(prateleira));
        prateleiras.Remove(organizada);
        vazias[organizada.Nome] = organizada;
        foreach (var caixa in prateleira.Caixas)
        {
            caixas.Remove(caixas.Single(c => c.Equals(caixa)));
        }
        organizadas.Add(prateleira);
    }

    public void DesfazerPrateleira(Prateleira prateleira)
    {
        var organizada = organizadas.FirstOrDefault(p => p.Equals(prateleira));
        if (organizada is null)
            return;
        organizadas.Remove(organizada);
        foreach (var caixa in organizada.Caixas)
            if (originais.TryGetValue(caixa.Nome, out var original) && !caixas.Any(c => c.Nome == caixa.Nome))
                caixas.Add(original);
        if (vazias.Remove(organizada.Nome, out var vazia))
            prateleiras.Add(vazia);
        else
            prateleiras.Add(new Prateleira { Nome = organizada.Nome, Altura = organizada.Altura, Largura = organizada.Largura, Profundidade = organizada.Profundidade, Ordem = organizada.Ordem });
        prateleiras.Sort((a, b) => a.Ordem.CompareTo(b.Ordem));
    }

    public void TrocarPorCaixaDisponivel(string nomeQueSaiu, string nomeQueEntrou)
    {
        var entrou = caixas.FirstOrDefault(c => c.Nome == nomeQueEntrou);
        if (entrou is not null)
            caixas.Remove(entrou);
        if (originais.TryGetValue(nomeQueSaiu, out var original) && !caixas.Any(c => c.Nome == nomeQueSaiu))
            caixas.Add(original);
    }
}