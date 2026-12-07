using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.Dominio.Gravidade;

/// <summary>Marca soluções que já garantem que nenhuma caixa fica sem apoio.</summary>
public interface ISolucaoComGravidade
{
}

/// <summary>
/// Envolve qualquer outra solução e corrige o resultado dela com a gravidade:
/// 1) restaura as dimensões reais das caixas (alguns algoritmos truncam para inteiro);
/// 2) assenta cada caixa de baixo para cima (ela "cai" até encostar em algo);
/// 3) descarta quem não tem apoio suficiente ou ficou fora da prateleira;
/// 4) encosta as caixas na frente e na esquerda (compactação);
/// 5) tenta reaproveitar o espaço liberado com as caixas descartadas e as que sobraram.
/// As caixas descartadas simplesmente não aparecem na prateleira, então continuam disponíveis para a próxima.
/// </summary>
public sealed class SolucaoOrganizadorComGravidade : ISolucaoOrganizador, ISolucaoComGravidade
{
    // Alguns algoritmos truncam as dimensões para inteiro (erro de até 1 unidade por caixa).
    // Só quando isso é detectado usamos tolerância; senão a verificação é exata.
    private const double ToleranciaTruncamento = 1.0;
    private const double ToleranciaLimiteTruncamento = 5.0;
    private const double ToleranciaExata = 1e-6;

    private readonly ISolucaoOrganizador interno;
    private readonly double minApoio;
    private readonly bool reaproveitar;
    private readonly bool compactar;
    private readonly ConfiguracaoOrganizacao? configuracao;

    /// <param name="configuracao">Se informada, o apoio mínimo e a restrição de orientação vêm dela a cada execução.</param>
    /// <param name="compactar">Encosta as caixas na frente e na esquerda antes de reaproveitar o espaço,
    /// juntando o vazio num bloco só.</param>
    public SolucaoOrganizadorComGravidade(ISolucaoOrganizador interno, double minApoio = 0.65, bool reaproveitar = true, bool compactar = true,
        ConfiguracaoOrganizacao? configuracao = null)
    {
        this.configuracao = configuracao;
        this.interno = interno;
        this.minApoio = minApoio;
        this.reaproveitar = reaproveitar;
        this.compactar = compactar;
    }

    public string Nome => $"{interno.Nome} + Gravidade";

    private double ApoioMinimo => configuracao?.MinApoio ?? minApoio;
    private RestricaoOrientacao Restricao => configuracao?.Orientacao ?? RestricaoOrientacao.Qualquer;

    public ResultadoOrganizacao Arrumar(IEnumerable<Caixa> caixas, Prateleira prateleira)
    {
        var lista = caixas.ToList();
        var resultado = interno.Arrumar(lista, prateleira);
        var corrigidas = resultado.Prateleiras.Select(p => Corrigir(p, lista)).ToList();
        return new ResultadoOrganizacao(Nome, corrigidas, resultado.CaixasSobrando);
    }

    private Prateleira Corrigir(Prateleira original, List<Caixa> disponiveis)
    {
        var porNome = new Dictionary<string, Caixa>();
        foreach (var c in disponiveis)
            porNome.TryAdd(c.Nome, c);

        var itens = original.Caixas
            .OrderBy(c => c.Y).ThenBy(c => c.Z).ThenBy(c => c.X)
            .Select(c => (arrumada: c, dims: DimensoesReais(c, porNome.GetValueOrDefault(c.Nome))))
            .Where(t => t.dims.l > 0 && t.dims.a > 0 && t.dims.p > 0)
            .ToList();
        var truncado = itens.Any(t =>
            Math.Abs(t.dims.l - (double)t.arrumada.Largura) > ToleranciaExata ||
            Math.Abs(t.dims.a - (double)t.arrumada.Altura) > ToleranciaExata ||
            Math.Abs(t.dims.p - (double)t.arrumada.Comprimento) > ToleranciaExata);
        var pos = truncado
            ? new Posicionador(original, ApoioMinimo, ToleranciaTruncamento, ToleranciaLimiteTruncamento)
            : new Posicionador(original, ApoioMinimo, ToleranciaExata);

        var restricao = Restricao;
        foreach (var (ca, dims) in itens)
        {
            // Caixa numa orientação que o usuário não quer fica de fora; o reaproveitamento tenta de novo nas permitidas.
            if (!Orientacoes.Permitida(restricao, dims.l, dims.a, dims.p))
                continue;
            pos.TentarFixar(porNome.GetValueOrDefault(ca.Nome) ?? ca, (double)ca.X, (double)ca.Z, dims.l, dims.a, dims.p);
        }

        if (compactar)
            pos.Compactar();

        if (reaproveitar)
        {
            var estrategia = new Estrategia(OrdemEixos.YZX, PreferenciaOrientacao.MenorTopo, restricao);
            var pendentes = disponiveis
                .Where(c => !pos.Contem(c))
                .OrderByDescending(c => c.Volume)
                .ToList();
            for (var passada = 0; passada < 2; passada++)
            {
                var mudou = false;
                for (var i = 0; i < pendentes.Count;)
                {
                    if (pos.TentarInserir(pendentes[i], estrategia))
                    {
                        pendentes.RemoveAt(i);
                        mudou = true;
                    }
                    else
                        i++;
                }
                if (!mudou) break;
            }
        }

        return pos.ParaPrateleira();
    }

    // Procura, entre as rotações da caixa original, a que mais se parece com a dimensão informada pelo algoritmo.
    private static (double l, double a, double p) DimensoesReais(CaixaArrumada arrumada, Caixa? original)
    {
        var rl = (double)arrumada.Largura;
        var ra = (double)arrumada.Altura;
        var rp = (double)arrumada.Comprimento;
        if (original is null)
            return (rl, ra, rp);

        var ol = (double)original.Largura;
        var oa = (double)original.Altura;
        var op = (double)original.Comprimento;
        (double l, double a, double p)[] rotacoes =
        {
            (ol, oa, op), (ol, op, oa), (oa, ol, op), (oa, op, ol), (op, ol, oa), (op, oa, ol)
        };
        var melhor = rotacoes[0];
        var menorDif = double.MaxValue;
        foreach (var r in rotacoes)
        {
            var dif = Math.Abs(r.l - rl) + Math.Abs(r.a - ra) + Math.Abs(r.p - rp);
            if (dif < menorDif)
            {
                menorDif = dif;
                melhor = r;
            }
        }
        // Se nada se parece (ex.: algoritmo não informou dimensões), usa as originais sem girar.
        return menorDif > 3 * ToleranciaLimiteTruncamento ? (ol, oa, op) : melhor;
    }
}
