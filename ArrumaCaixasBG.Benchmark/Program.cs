using System.Diagnostics;
using ArrumaCaixasBG.Benchmark;
using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Interfaces;
using ArrumaCaixasBG.Dominio.Gravidade;
using Microsoft.Extensions.DependencyInjection;

// Uso: dotnet run -c Release --project ArrumaCaixasBG.Benchmark -- [--filtro texto] [--cenario texto] [--plano | --so-plano] [--exp] [--apoio 0.5] [--orientacao pe|deitada] [--esforco rapido|normal|profundo]
// Compara os algoritmos nos cenários sintéticos: caixas colocadas, % do volume da prateleira, tempo e validade.
var filtro = Argumento("--filtro");
var filtroCenario = Argumento("--cenario");
var soPlano = args.Contains("--so-plano");
var plano = args.Contains("--plano") || soPlano;

var services = new ServiceCollection();
services.AddSolucoesComoCaixa();
services.AddGravidadeNasSolucoes();
using var provider = services.BuildServiceProvider();
var configuracao = provider.GetRequiredService<ConfiguracaoOrganizacao>();
if (Argumento("--apoio") is { } apoioTexto)
    configuracao.MinApoio = double.Parse(apoioTexto, System.Globalization.CultureInfo.InvariantCulture);
var restricao = Argumento("--orientacao") switch
{
    "pe" => RestricaoOrientacao.EmPe,
    "deitada" => RestricaoOrientacao.Deitada,
    _ => RestricaoOrientacao.Qualquer
};
configuracao.Orientacao = restricao;
if (Argumento("--esforco") is { } esforcoTexto)
    configuracao.Esforco = Enum.Parse<NivelEsforco>(esforcoTexto, ignoreCase: true);
var todas = provider.GetServices<ISolucaoOrganizador>().ToList();
if (args.Contains("--exp"))
    todas.AddRange(Experimentos.Criar());
// O filtro aceita alternativas separadas por | (ex.: --filtro "EXP|Estável (com").
var solucoes = todas
    .Where(s => filtro is null || filtro.Split('|').Any(f => s.Nome.Contains(f, StringComparison.OrdinalIgnoreCase)))
    .ToList();

var cenarios = Cenarios.Todos()
    .Where(c => filtroCenario is null || c.Nome.Contains(filtroCenario, StringComparison.OrdinalIgnoreCase))
    .ToList();

if (args.Contains("--perfil"))
{
    // Mede a busca local sozinha: iteracoes por segundo e aproveitamento por numero de iteracoes.
    foreach (var cenario in cenarios.Where(c => c.Prateleiras.Count == 1))
    {
        var prat = cenario.Prateleiras[0];
        Console.WriteLine($"\n{cenario.Nome}");
        foreach (var iteracoes in new[] { 0, 100, 400, 1500 })
        {
            var busca = new ArrumaCaixasBG.Dominio.Gravidade.BuscaEmpacotamento(prat, cenario.Caixas, 0.65, ArrumaCaixasBG.Dominio.Gravidade.RestricaoOrientacao.Qualquer);
            var relogio = Stopwatch.StartNew();
            var r = await busca.ExecutarAsync(1, iteracoes, 600_000, CancellationToken.None, false);
            relogio.Stop();
            var p = r.Posicionador.ParaPrateleira();
            Console.WriteLine($"  {iteracoes,5} iteracoes: {p.Caixas.Count(),3} caixas  {p.Caixas.Sum(c => c.Volume) / prat.Volume,6:P1}  {relogio.ElapsedMilliseconds,7} ms  ({(iteracoes == 0 ? 0 : relogio.ElapsedMilliseconds / (double)iteracoes):N1} ms/iter)  {(Validador.Conferir(p, configuracao.MinApoio, restricao: restricao).Count == 0 ? "ok" : "INVALIDO")}");
        }
    }
    return;
}

if (!soPlano)
{
    Console.WriteLine("== Uma prateleira por vez (recebe o conjunto de caixas todo) ==");
    foreach (var cenario in cenarios.Where(c => c.Prateleiras.Count == 1))
    {
        var prat = cenario.Prateleiras[0];
        Console.WriteLine($"\n{cenario.Nome}  [{prat.Largura}x{prat.Altura}x{prat.Profundidade}, {cenario.Caixas.Count} caixas, volume das caixas = {Litros(cenario.Caixas.Sum(c => c.Volume)):N1} L, prateleira = {Litros(prat.Volume):N1} L]");
        Console.WriteLine($"{"Algoritmo",-46} {"caixas",6} {"uso",7} {"ms",8}  validade");
        foreach (var s in solucoes)
        {
            var relogio = Stopwatch.StartNew();
            ResultadoOrganizacao r;
            try { r = s.Arrumar(cenario.Caixas, prat); }
            catch (Exception ex)
            {
                Console.WriteLine($"{s.Nome,-46} ERRO: {ex.Message.Split('\n')[0]}");
                continue;
            }
            relogio.Stop();
            var melhor = r.Prateleiras.OrderByDescending(p => p.Caixas.Sum(c => c.Volume)).First();
            var vol = melhor.Caixas.Sum(c => c.Volume);
            var problemas = Validador.Conferir(melhor, configuracao.MinApoio, restricao: restricao);
            Console.WriteLine($"{s.Nome,-46} {melhor.Caixas.Count(),6} {vol / prat.Volume,7:P1} {relogio.ElapsedMilliseconds,8}  {(problemas.Count == 0 ? "ok" : problemas.Count + " problema(s): " + problemas[0])}");
        }
    }
}

if (plano)
{
    Console.WriteLine("\n== Organizar tudo (varias prateleiras) ==");
    foreach (var cenario in cenarios.Where(c => c.Prateleiras.Count > 1))
    {
        var org = new OrganizacaoInterativa(new RepositorioCaixasMemoria(cenario.Caixas), new RepositorioPrateleirasMemoria(cenario.Prateleiras), solucoes);
        org.Iniciar();
        var relogio = Stopwatch.StartNew();
        var p = await org.PlanejarTudoAsync(solucoes, org.PrateleirasVazias(), org.CaixasDisponiveis(), CancellationToken.None);
        relogio.Stop();
        var volPrat = cenario.Prateleiras.Sum(x => x.Volume);
        var invalidas = p is null ? 0 : p.Prateleiras.Sum(x => Validador.Conferir(x, configuracao.MinApoio, restricao: restricao).Count);
        Console.WriteLine($"{cenario.Nome,-48} caixas {p?.CaixasColocadas ?? 0,3}/{cenario.Caixas.Count,-3} volume {(p?.VolumeColocado ?? 0) / volPrat,6:P1} das prateleiras  {relogio.Elapsed.TotalSeconds,6:N1}s  {(invalidas == 0 ? "ok" : invalidas + " problema(s)")}  [{p?.Estrategia}]");
    }
}

static decimal Litros(decimal mm3) => mm3 / 1_000_000m;

string? Argumento(string nome)
{
    var i = Array.IndexOf(args, nome);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
