namespace ArrumaCaixasBG.Dominio.Interfaces;

public interface IOrganizacaoInterativa
{
    IEnumerable<Caixa> CaixasDisponiveis();
    IEnumerable<Prateleira> PrateleirasVazias();
    IEnumerable<ISolucaoOrganizador> SolucoesDisponiveis();
    IEnumerable<Prateleira> PrateleirasOrganizadas();

    void Iniciar();

    /// <summary>
    /// Começa a partir de uma organização já gravada: as caixas da área "Sem Prateleira" ficam disponíveis,
    /// as prateleiras com caixas vão para as organizadas e as prateleiras vazias ficam livres.
    /// </summary>
    void IniciarDeArquivo(IEnumerable<Prateleira> prateleirasDoArquivo);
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

    /// <summary>
    /// Tira a caixa de uma prateleira organizada. Se <paramref name="definitivamente"/> for falso ela volta para as
    /// disponíveis; senão deixa de existir nesta sessão. Devolve falso se a caixa não está em nenhuma organizada.
    /// </summary>
    bool ExcluirCaixa(string nome, bool definitivamente);

    /// <summary>
    /// Põe numa prateleira organizada as caixas de <paramref name="resultado"/>, que foi arrumada numa prateleira virtual
    /// do tamanho de <paramref name="espaco"/>. As caixas saem das disponíveis e suas posições são deslocadas para o espaço.
    /// </summary>
    void PreencherEspaco(Prateleira destino, Prateleira resultado, EspacoVazio espaco);
}
