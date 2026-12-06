using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.Dominio;

public class OrganizacaoInterativa : IOrganizacaoInterativa
{
    private readonly IRepositorioCaixas repositorioCaixas;
    private readonly IRepositorioPrateleiras repositorioPrateleiras;
    private readonly IEnumerable<ISolucaoOrganizador> solucoes;
    private readonly List<Caixa> caixas = new();
    private readonly List<Prateleira> prateleiras = new();

    private readonly List<Prateleira> organizadas = new();
    private readonly Dictionary<string, Caixa> originais = new();
    private readonly Dictionary<string, Prateleira> vazias = new();


    public OrganizacaoInterativa(
        IRepositorioCaixas repositorioCaixas,
        IRepositorioPrateleiras repositorioPrateleiras,
        IEnumerable<ISolucaoOrganizador> solucoes)
    {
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
        IProgress<ProgressoOrganizacao>? progresso = null)
    {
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
                await Task.Delay(30);
                resultados[i] = solucao.Arrumar(caixasArray, prateleira);
                concluidos++;
            }
            progresso?.Report(new ProgressoOrganizacao(concluidos, total, "Concluído"));
        }
        else
        {
            var tarefas = trabalhos.Select((t, i) => Task.Run(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                    return;
                resultados[i] = t.solucao.Arrumar(caixasArray, t.prateleira);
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