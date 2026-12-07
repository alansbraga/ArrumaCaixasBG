using ArrumaCaixasBG.Dominio.Gravidade;
using ArrumaCaixasBG.Dominio.Interfaces;
using ArrumaCaixasBG.SolucaoCaixa;
using Sharp3DBinPacking.Algorithms;
using Sharp3DBinPacking.Internal;

namespace ArrumaCaixasBG.Benchmark;

/// <summary>Variações dos algoritmos que ainda não estão registradas no app, para comparar com o que já existe (--exp).</summary>
internal static class Experimentos
{
    public static IEnumerable<ISolucaoOrganizador> Criar()
    {
        foreach (var compactar in new[] { false, true })
        {
            var sufixo = compactar ? "com compactacao" : "sem compactacao";
            yield return new SolucaoOrganizadorComGravidade(new SolucaoOrganizadorBinPacking(p => new BinPackShelfAlgorithm(p,
                FreeRectChoiceHeuristic.RectBestAreaFit, GuillotineSplitHeuristic.SplitLongerLeftoverAxis, ShelfChoiceHeuristic.ShelfFirstFit),
                $"EXP Prateleira primeiro encaixe {sufixo}"), compactar: compactar);
            yield return new SolucaoOrganizadorComGravidade(new SolucaoOrganizadorBinPacking(p => new BinPackGuillotineAlgorithm(p,
                FreeCuboidChoiceHeuristic.CuboidMinHeight, GuillotineSplitHeuristic.SplitLongerLeftoverAxis),
                $"EXP Guilhotina maior sobra {sufixo}"), compactar: compactar);
        }
    }
}
