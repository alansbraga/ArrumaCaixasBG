using ArrumaCaixasBG.Dominio.Interfaces;
using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Gravidade;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

public static class Startup
{
    public static IServiceCollection AddArrumaCaixaBGDominio(this IServiceCollection services)
    {
        services.AddTransient<IOrganizadorCaixas, OrganizadorCaixas>();

        return services;
    }

    public static IServiceCollection AddArrumaCaixasInterativas(this IServiceCollection services)
    {
        services.TryAddSingleton<ConfiguracaoOrganizacao>();
        services.AddScoped<IOrganizacaoInterativa, OrganizacaoInterativa>();
        return services;
    }

    /// <summary>
    /// Envolve todas as soluções já registradas (ISolucaoOrganizador) com a correção de gravidade.
    /// Chamar DEPOIS de registrar todas as soluções.
    /// </summary>
    /// <param name="manterOriginais">true = mantém também as versões sem correção (podem deixar caixas sem apoio).</param>
    /// <param name="minApoio">Fração mínima da base da caixa que precisa estar apoiada (0..1), usada quando não há <see cref="ConfiguracaoOrganizacao"/> registrada.</param>
    public static IServiceCollection AddGravidadeNasSolucoes(this IServiceCollection services, bool manterOriginais = false, double minApoio = 0.65)
    {
        var originais = services.Where(d => d.ServiceType == typeof(ISolucaoOrganizador)).ToList();
        foreach (var d in originais)
        {
            var descritor = d;
            services.Add(ServiceDescriptor.Describe(typeof(ISolucaoOrganizador), sp =>
            {
                var interno = (ISolucaoOrganizador)(descritor.ImplementationInstance
                    ?? descritor.ImplementationFactory?.Invoke(sp)
                    ?? ActivatorUtilities.CreateInstance(sp, descritor.ImplementationType!));
                return interno is ISolucaoComGravidade
                    ? interno
                    : new SolucaoOrganizadorComGravidade(interno, minApoio, configuracao: sp.GetService<ConfiguracaoOrganizacao>());
            }, descritor.Lifetime));
            if (!manterOriginais)
                services.Remove(descritor);
        }
        return services;
    }
}
