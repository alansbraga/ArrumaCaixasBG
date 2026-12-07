using ArrumaCaixasBG.Dominio.Interfaces;
using ArrumaCaixasBG.SolucaoCaixa;

namespace ArrumaCaixasBG.Benchmark;

/// <summary>Variações dos algoritmos que ainda não estão registradas no app, para comparar com o que já existe (--exp).</summary>
internal static class Experimentos
{
    public static IEnumerable<ISolucaoOrganizador> Criar()
    {
        yield return new SolucaoOrganizadorEstavel("EXP Estavel sem contato", incluirContato: false);
        yield return new SolucaoOrganizadorEstavel("EXP Estavel com contato", incluirContato: true);
        yield return new SolucaoOrganizadorEstavel("EXP Estavel com contato + melhor encaixe", incluirContato: true, melhorEncaixe: true);
        yield return new SolucaoOrganizadorEstavel("EXP Rapido sem contato", rapido: true, incluirContato: false);
        yield return new SolucaoOrganizadorEstavel("EXP Rapido com contato", rapido: true, incluirContato: true);
        yield return new SolucaoOrganizadorEstavel("EXP Rapido com contato + melhor encaixe", rapido: true, incluirContato: true, melhorEncaixe: true);
    }
}
