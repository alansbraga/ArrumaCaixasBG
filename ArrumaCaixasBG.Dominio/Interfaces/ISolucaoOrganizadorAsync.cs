namespace ArrumaCaixasBG.Dominio.Interfaces;

/// <summary>
/// Solução que pode trabalhar por muito tempo e por isso devolve o controle à interface de vez em quando
/// (no navegador há uma só thread), aceita cancelamento e muda o esforço conforme o uso.
/// <see cref="ISolucaoOrganizador.Arrumar"/> continua existindo e roda tudo de uma vez, no esforço normal.
/// </summary>
public interface ISolucaoOrganizadorAsync : ISolucaoOrganizador
{
    Task<ResultadoOrganizacao> ArrumarAsync(IEnumerable<Caixa> caixas, Prateleira prateleira,
        NivelEsforco esforco, CancellationToken cancellationToken);
}
