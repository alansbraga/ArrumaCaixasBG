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
    /// <param name="esforco">Esforço das soluções de busca (<see cref="ISolucaoOrganizadorAsync"/>); nulo usa o da configuração.</param>
    Task<IEnumerable<ResultadoOrganizacao>> OrganizarAsync(IEnumerable<ISolucaoOrganizador> solucoesLocal,
        IEnumerable<Prateleira> prateleirasLocal,
        IEnumerable<Caixa> caixasLocal,
        CancellationToken cancellationToken,
        IProgress<ProgressoOrganizacao>? progresso = null,
        NivelEsforco? esforco = null);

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

    /// <summary>
    /// Organiza tudo de uma vez: testa várias estratégias de distribuição das caixas pelas prateleiras
    /// (ordem do arquivo, maiores primeiro, menores primeiro e melhor aproveitamento primeiro) e devolve a melhor.
    /// Não altera o estado; use <see cref="AplicarPlano"/> para valer. Nulo se nada coube.
    /// </summary>
    Task<PlanoOrganizacao?> PlanejarTudoAsync(IEnumerable<ISolucaoOrganizador> solucoesLocal,
        IEnumerable<Prateleira> prateleirasLocal,
        IEnumerable<Caixa> caixasLocal,
        CancellationToken cancellationToken,
        IProgress<ProgressoOrganizacao>? progresso = null);

    /// <summary>Usa todas as prateleiras do plano (como <see cref="UsarPrateleira"/> faria uma a uma).</summary>
    void AplicarPlano(PlanoOrganizacao plano);

    /// <summary>
    /// Percorre as prateleiras organizadas e, em cada uma, preenche o maior espaço vazio com as caixas disponíveis
    /// (rodando os algoritmos só nele), repetindo até nada mais caber.
    /// </summary>
    Task<ResumoMelhoria> MelhorarEspacosAsync(IEnumerable<ISolucaoOrganizador> solucoesLocal,
        CancellationToken cancellationToken,
        IProgress<ProgressoOrganizacao>? progresso = null);
}
