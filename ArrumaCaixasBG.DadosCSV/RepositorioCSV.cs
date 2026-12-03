using ArrumaCaixasBG.Dominio.Interfaces;

namespace ArrumaCaixasBG.DadosCSV;

internal abstract class RepositorioCSV<T> : IRepositorio<T>
{
    private readonly IOrigemDados origemDados;

    protected RepositorioCSV(IOrigemDados origemDados)
    {
        this.origemDados = origemDados;
    }

    protected abstract string NomeArquivo();
    protected abstract ResultadoLeitura<T> Ler(byte[] conteudo);

    public IEnumerable<T> LerTodos()
    {
        byte[] conteudo;
        using (var stream = origemDados.LerDados(NomeArquivo()))
        using (var memoria = new MemoryStream())
        {
            stream.CopyTo(memoria);
            conteudo = memoria.ToArray();
        }

        var resultado = Ler(conteudo);
        if (!resultado.Valido)
            throw new DadosCsvException(NomeArquivo(), resultado.Erros);
        return resultado.Itens;
    }
}
