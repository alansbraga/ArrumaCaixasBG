namespace ArrumaCaixasBG.Dominio;

/// <summary>Andamento de uma organização: quantos pares (prateleira x algoritmo) já terminaram.</summary>
public readonly record struct ProgressoOrganizacao(int Concluidos, int Total, string Descricao)
{
    public double Percentual => Total == 0 ? 0 : 100.0 * Concluidos / Total;
}
