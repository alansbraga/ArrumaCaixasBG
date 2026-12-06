using ArrumaCaixasBG.Dominio;

namespace ArrumaCaixasBG.Blazor.Codigo;

public class InicioOrganizacao
{
    public byte[] Prateleiras { get; set; } = Array.Empty<byte>();
    public byte[] Caixas { get; set; } = Array.Empty<byte>();

    /// <summary>Quando preenchido, o início é a partir de uma organização já gravada (e os CSV são ignorados).</summary>
    public IReadOnlyList<Prateleira>? PrateleirasGravadas { get; set; }
}
