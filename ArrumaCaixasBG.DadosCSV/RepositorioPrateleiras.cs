using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.DadosCSV;

internal class RepositorioPrateleiras : RepositorioCSV<Prateleira>, IRepositorioPrateleiras
{
    public RepositorioPrateleiras(IOrigemDados origem) : base(origem)
    {
    }

    protected override ResultadoLeitura<Prateleira> Ler(byte[] conteudo) => LeitorDados.LerPrateleiras(conteudo);

    protected override string NomeArquivo() => Constantes.IdPrateleiras;
}
