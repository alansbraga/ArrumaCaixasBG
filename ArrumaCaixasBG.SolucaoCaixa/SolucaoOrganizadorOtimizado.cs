using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Gravidade;
using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.SolucaoCaixa;

/// <summary>
/// Busca local (recozimento simulado) sobre a ordem, a rotação e a estratégia de posicionamento, usando o mesmo
/// empacotador estável (gravidade e apoio garantidos) dos outros algoritmos como decodificador.
/// Costuma achar um pouco mais de aproveitamento que a varredura fixa do "Estável", ao custo de mais tempo.
/// </summary>
internal sealed class SolucaoOrganizadorOtimizado : ISolucaoOrganizadorAsync, ISolucaoComGravidade
{
    private readonly ConfiguracaoOrganizacao? configuracao;
    private readonly double minApoio;
    private readonly int semente;

    public string Nome { get; }

    public SolucaoOrganizadorOtimizado(string nome = "Otimizado (busca local)", ConfiguracaoOrganizacao? configuracao = null,
        double minApoio = 0.65, int semente = 20240602)
    {
        Nome = nome;
        this.configuracao = configuracao;
        this.minApoio = minApoio;
        this.semente = semente;
    }

    // Iterações máximas e tempo máximo (ms) por prateleira. O tempo é só uma trava de segurança:
    // com a mesma semente e dentro do tempo o resultado é sempre o mesmo.
    private static (int Iteracoes, int TempoMs) Orcamento(NivelEsforco esforco) => esforco switch
    {
        NivelEsforco.Rapido => (60, 1500),
        NivelEsforco.Profundo => (1500, 30000),
        _ => (400, 8000)
    };

    public ResultadoOrganizacao Arrumar(IEnumerable<Caixa> caixas, Prateleira prateleira)
        => Executar(caixas, prateleira, configuracao?.Esforco ?? NivelEsforco.Normal, CancellationToken.None, ceder: false)
            .GetAwaiter().GetResult();

    public Task<ResultadoOrganizacao> ArrumarAsync(IEnumerable<Caixa> caixas, Prateleira prateleira,
        NivelEsforco esforco, CancellationToken cancellationToken)
        => Executar(caixas, prateleira, esforco, cancellationToken, ceder: OperatingSystem.IsBrowser());

    private async Task<ResultadoOrganizacao> Executar(IEnumerable<Caixa> caixas, Prateleira prateleira,
        NivelEsforco esforco, CancellationToken cancellationToken, bool ceder)
    {
        var apoio = configuracao?.MinApoio ?? minApoio;
        var restricao = configuracao?.Orientacao ?? RestricaoOrientacao.Qualquer;
        var busca = new BuscaEmpacotamento(prateleira, caixas, apoio, restricao);
        var (iteracoes, tempoMs) = Orcamento(esforco);
        var resultado = await busca.ExecutarAsync(semente, iteracoes, tempoMs, cancellationToken, ceder);
        return new ResultadoOrganizacao(Nome, new[] { resultado.Posicionador.ParaPrateleira() }, resultado.Sobras);
    }
}
