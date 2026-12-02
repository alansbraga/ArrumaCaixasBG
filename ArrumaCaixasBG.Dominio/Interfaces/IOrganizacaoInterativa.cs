namespace ArrumaCaixasBG.Dominio.Interfaces;

public interface IOrganizacaoInterativa
{
    IEnumerable<Caixa> CaixasDisponiveis();
    IEnumerable<Prateleira> PrateleirasVazias();
    IEnumerable<ISolucaoOrganizador> SolucoesDisponiveis();
    IEnumerable<Prateleira> PrateleirasOrganizadas();

    void Iniciar();
    Task<IEnumerable<ResultadoOrganizacao>> OrganizarAsync(IEnumerable<ISolucaoOrganizador> solucoesLocal,
        IEnumerable<Prateleira> prateleirasLocal,
        IEnumerable<Caixa> caixasLocal,
        CancellationToken cancellationToken,
        IProgress<ProgressoOrganizacao>? progresso = null);

    void UsarPrateleira(Prateleira prateleira);

    /// <summary>Desfaz a organização de uma prateleira: ela volta a ficar vazia e suas caixas voltam a ficar disponíveis.</summary>
    void DesfazerPrateleira(Prateleira prateleira);

    /// <summary>
    /// Registra que, numa prateleira já organizada, a caixa <paramref name="nomeQueSaiu"/> foi trocada pela caixa
    /// <paramref name="nomeQueEntrou"/>, que estava sem prateleira: a primeira volta para as disponíveis e a segunda deixa de estar.
    /// </summary>
    void TrocarPorCaixaDisponivel(string nomeQueSaiu, string nomeQueEntrou);
}