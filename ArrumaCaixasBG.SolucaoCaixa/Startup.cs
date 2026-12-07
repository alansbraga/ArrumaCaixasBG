using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Interfaces;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ArrumaCaixasBG.SolucaoCaixa;
using Sharp3DBinPacking.Algorithms;
using Sharp3DBinPacking.Internal;

namespace Microsoft.Extensions.DependencyInjection;

public static class Startup
{
    public static IServiceCollection AddSolucoesComoCaixa(this IServiceCollection services)
    {
        services.TryAddSingleton<ConfiguracaoOrganizacao>();
        services.AddTransient<ISolucaoOrganizador>(s => 
            new SolucaoOrganizadorBinPacking(parameter => new BinPackShelfAlgorithm(
                parameter,
                FreeRectChoiceHeuristic.RectBestAreaFit,
                GuillotineSplitHeuristic.SplitLongerLeftoverAxis,
                ShelfChoiceHeuristic.ShelfFirstFit), "Prateleira Melhor Area / Primeiro Encaixe"));
        services.AddTransient<ISolucaoOrganizador>(s =>
            new SolucaoOrganizadorBinPacking(
                parameter => new BinPackShelfAlgorithm(
                    parameter,
                    FreeRectChoiceHeuristic.RectBestAreaFit,
                    GuillotineSplitHeuristic.SplitLongerLeftoverAxis,
                    ShelfChoiceHeuristic.ShelfNextFit),
                "Prateleira Melhor area / Próximo Encaixe"));
        services.AddTransient<ISolucaoOrganizador>(s =>
            new SolucaoOrganizadorBinPacking(
                parameter => new BinPackGuillotineAlgorithm(
                    parameter,
                    FreeCuboidChoiceHeuristic.CuboidMinHeight,
                    GuillotineSplitHeuristic.SplitLongerLeftoverAxis),
                "Guilhotina Menor altura Maior Sobra"));
        services.AddTransient<ISolucaoOrganizador>(s =>
            new SolucaoOrganizadorBinPacking(
                parameter => new BinPackGuillotineAlgorithm(
                    parameter,
                    FreeCuboidChoiceHeuristic.CuboidMinHeight,
                    GuillotineSplitHeuristic.SplitShorterLeftoverAxis),
                "Guilhotina Menor altura Menor Sobra"
                ));
        services.AddTransient<ISolucaoOrganizador>(s =>
            new SolucaoOrganizadorEstavel("Estável (com apoio garantido)", incluirContato: true, melhorEncaixe: true,
                configuracao: s.GetRequiredService<ConfiguracaoOrganizacao>()));
        services.AddTransient<ISolucaoOrganizador>(s =>
            new SolucaoOrganizadorOtimizado("Otimizado (busca local)", s.GetRequiredService<ConfiguracaoOrganizacao>()));
        // No navegador cada execução é bem mais lenta, então a versão com ordens aleatórias só existe fora dele.
        if (!OperatingSystem.IsBrowser())
            services.AddTransient<ISolucaoOrganizador>(s =>
                new SolucaoOrganizadorEstavel("Estável + Ordens Aleatórias", tentativasAleatorias: 24, incluirContato: true, melhorEncaixe: true,
                    configuracao: s.GetRequiredService<ConfiguracaoOrganizacao>()));

        return services;
    }
}
