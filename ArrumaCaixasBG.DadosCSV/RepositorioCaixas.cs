using ArrumaCaixasBG.Dominio;
using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.DadosCSV;

internal class RepositorioCaixas : RepositorioCSV<Caixa>, IRepositorioCaixas
{
    public RepositorioCaixas(IOrigemDados origem) : base(origem)
    {
    }

    protected override ResultadoLeitura<Caixa> Ler(byte[] conteudo) => LeitorDados.LerCaixas(conteudo);

    protected override string NomeArquivo() => Constantes.IdCaixas;
}
