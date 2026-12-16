namespace ExtendFile.Noctua.Domain.Modules.Shared.Services;

/// <summary>
/// Posição fracionária para ordenar cartões e itens sem renumerar a coluna inteira a cada movimento.
/// Quando a distância entre vizinhos fica menor que <see cref="MinGap"/>, quem move renormaliza a lista
/// (<see cref="Renormalized"/>).
/// </summary>
public static class FractionalPosition
{
    public const double Step = 1024;
    public const double MinGap = 1e-6;

    public static double Renormalized(int index) => (index + 1) * Step;

    public static double Top(IReadOnlyList<double> sortedOthers)
        => sortedOthers.Count == 0 ? Step : sortedOthers[0] - Step;

    public static double Bottom(IReadOnlyList<double> sortedOthers)
        => sortedOthers.Count == 0 ? Step : sortedOthers[^1] + Step;

    /// <summary>
    /// Posição para ficar no <paramref name="index"/> (0 = topo) entre as posições já ordenadas dos demais.
    /// Índice fora da faixa vai para o topo ou o fim. <c>NeedsRenormalization</c> indica que o espaço acabou.
    /// </summary>
    public static (double Position, bool NeedsRenormalization) At(IReadOnlyList<double> sortedOthers, int index)
    {
        if (index <= 0)
            return (Top(sortedOthers), false);
        if (index >= sortedOthers.Count)
            return (Bottom(sortedOthers), false);

        var before = sortedOthers[index - 1];
        var after = sortedOthers[index];
        var middle = before + (after - before) / 2;
        return (middle, (after - before) / 2 < MinGap);
    }
}
