using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.Benchmark;

internal sealed class RepositorioCaixasMemoria(IEnumerable<Caixa> caixas) : IRepositorioCaixas
{
    public IEnumerable<Caixa> LerTodos() => caixas.ToArray();
}

internal sealed class RepositorioPrateleirasMemoria(IEnumerable<Prateleira> prateleiras) : IRepositorioPrateleiras
{
    public IEnumerable<Prateleira> LerTodos() => prateleiras.Select(p => new Prateleira
    {
        Nome = p.Nome, Altura = p.Altura, Largura = p.Largura, Profundidade = p.Profundidade, Ordem = p.Ordem
    }).ToArray();
}
