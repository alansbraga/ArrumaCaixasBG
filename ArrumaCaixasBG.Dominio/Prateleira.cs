using System;

namespace ArrumaCaixasBG.Dominio;
public class Prateleira : IEquatable<Prateleira>
{
    private readonly List<CaixaArrumada> caixas;

    public string Nome { get; set; } = string.Empty;
    public decimal Altura { get; set; }
    public decimal Largura { get; set; }
    public int Ordem { get; set; }

    /// <summary>Área que só guarda caixas sem prateleira (sem limites de tamanho nem apoio).</summary>
    public bool SemLimite { get; set; }

    public decimal Profundidade { get; set; }

    public Prateleira()
    {
        caixas = new List<CaixaArrumada>();
    }

    public decimal Volume => Altura * Largura * Profundidade;
    public decimal VolumeNaoUtilizado => Volume - caixas.Sum(c => c.Volume);
    public IEnumerable<CaixaArrumada> Caixas {
        get => caixas.ToArray();
        set => SubstituiCaixas(value);
    }

    public void SubstituiCaixas(IEnumerable<CaixaArrumada> novasCaixas)
    {
        caixas.Clear();
        caixas.AddRange(novasCaixas);
    }
    /// <summary>
    /// Inverte a frente com o fundo: cada caixa vai para a posição espelhada no eixo Z (profundidade).
    /// Os tamanhos e as alturas não mudam, então o apoio de uma caixa na outra continua o mesmo.
    /// </summary>
    public void InverterFrenteFundo()
    {
        foreach (var caixa in caixas)
            caixa.Z = Math.Round(Profundidade - (caixa.Z + caixa.Comprimento), 3);
    }

    public override string ToString()
    {
        return $"({Altura,6} x {Largura,6} x {Profundidade,6}) {Nome}";
    }

    public bool Equals(Prateleira? other)
    {
        if (other is null)
            return false;

        return Nome == other.Nome;
    }

    public override int GetHashCode()
    {
        return Nome.GetHashCode();
    }
}