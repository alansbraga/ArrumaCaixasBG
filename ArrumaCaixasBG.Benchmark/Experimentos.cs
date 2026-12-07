using ArrumaCaixasBG.Dominio.Gravidade;
using ArrumaCaixasBG.Dominio.Interfaces;
using ArrumaCaixasBG.SolucaoCaixa;

namespace ArrumaCaixasBG.Benchmark;

/// <summary>Variações dos algoritmos que ainda não estão registradas no app, para comparar com o que já existe (--exp).</summary>
internal static class Experimentos
{
    public static IEnumerable<ISolucaoOrganizador> Criar()
    {
        yield return new SolucaoOrganizadorEstavel("EXP Estavel completo", rapido: false, modo: ModoCandidatos.Completo);
        yield return new SolucaoOrganizadorEstavel("EXP Estavel pontos extremos", rapido: false, modo: ModoCandidatos.PontosExtremos);
    }
}
