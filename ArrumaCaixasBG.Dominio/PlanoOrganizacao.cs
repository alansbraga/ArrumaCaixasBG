namespace ArrumaCaixasBG.Dominio;

/// <summary>
/// Resultado de "organizar tudo": a melhor distribuição das caixas pelas prateleiras entre as estratégias testadas.
/// </summary>
/// <param name="Estrategia">Nome da estratégia vencedora.</param>
/// <param name="Prateleiras">Prateleiras já arrumadas (só as que receberam caixas), na ordem em que serão usadas.</param>
/// <param name="CaixasColocadas">Quantas caixas ficaram em prateleiras.</param>
/// <param name="CaixasSobrando">Quantas caixas oferecidas ficaram sem prateleira.</param>
/// <param name="VolumeColocado">Volume (mm³) das caixas colocadas.</param>
/// <param name="Comparacao">Uma linha por estratégia testada, para mostrar ao usuário como cada uma se saiu.</param>
public sealed record PlanoOrganizacao(
    string Estrategia,
    IReadOnlyList<Prateleira> Prateleiras,
    int CaixasColocadas,
    int CaixasSobrando,
    decimal VolumeColocado,
    IReadOnlyList<string> Comparacao);

/// <summary>Resumo de "melhorar tudo": o que foi encaixado nos espaços vazios das prateleiras já organizadas.</summary>
/// <param name="CaixasColocadas">Caixas que saíram das disponíveis e entraram em espaços vazios.</param>
/// <param name="PrateleirasMelhoradas">Nomes das prateleiras que receberam alguma caixa.</param>
/// <param name="Preenchimentos">Quantos espaços vazios foram preenchidos.</param>
public sealed record ResumoMelhoria(int CaixasColocadas, IReadOnlyList<string> PrateleirasMelhoradas, int Preenchimentos);
