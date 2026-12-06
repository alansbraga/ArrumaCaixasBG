namespace ArrumaCaixasBG.Blazor.Codigo;

/// <summary>Pedido de exclusão de uma caixa de uma prateleira organizada.</summary>
/// <param name="Nome">Nome da caixa.</param>
/// <param name="Definitivamente">Verdadeiro: some de vez; falso: volta para as caixas disponíveis.</param>
public sealed record ExclusaoCaixa(string Nome, bool Definitivamente);
