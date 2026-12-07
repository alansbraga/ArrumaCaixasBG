using System.Diagnostics;

namespace ArrumaCaixasBG.Dominio;

/// <summary>
/// Devolve o controle ao navegador (WASM tem uma thread só) sem depender de timers.
/// Timers de abas ocultas/cobertas são limitados a 1 disparo por segundo (ou por minuto) pelo
/// navegador; por isso <see cref="Ceder"/> pode ser trocado por um yield que não usa timer, e só se
/// cede depois de <see cref="OrcamentoMs"/> de trabalho seguido, para ceder poucas vezes.
/// </summary>
public static class Cessao
{
    private static readonly Stopwatch relogio = Stopwatch.StartNew();
    private static long ultimaCessao;

    /// <summary>Quanto trabalho seguido (ms) é aceitável antes de devolver o controle.</summary>
    public static int OrcamentoMs { get; set; } = 60;

    /// <summary>Como ceder. O front-end Blazor troca por um yield via MessageChannel.</summary>
    public static Func<Task> Ceder { get; set; } = async () => await Task.Yield();

    /// <summary>Cede somente se já passou o orçamento de tempo desde a última cessão. Só age no navegador.</summary>
    public static ValueTask CederSeNecessario()
    {
        if (!OperatingSystem.IsBrowser() || relogio.ElapsedMilliseconds - ultimaCessao < OrcamentoMs)
            return default;
        return new ValueTask(CederAgora());
    }

    /// <summary>Cede sempre (ex.: para a tela desenhar um painel antes do trabalho pesado).</summary>
    public static async Task CederAgora()
    {
        await Ceder();
        ultimaCessao = relogio.ElapsedMilliseconds;
    }
}
