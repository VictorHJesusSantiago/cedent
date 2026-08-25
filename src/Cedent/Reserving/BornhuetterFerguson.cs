using System.Text;

namespace Cedent.Reserving;

/// <summary>
/// Bornhuetter-Ferguson: a chain ladder that does not believe the newest accident year.
/// </summary>
/// <remarks>
/// <para>
/// The chain ladder projects the newest year by multiplying one observation by a factor that
/// can be four or five. If that observation happens to be low -- one large claim reported a
/// month late -- the whole year comes out low, multiplied.
/// </para>
/// <para>
/// Bornhuetter-Ferguson replaces the multiplication with an addition. It takes an expected
/// ultimate from outside the triangle -- premium times an expected loss ratio -- and adds only
/// the <em>unreported</em> share of it to what has actually been reported:
/// </para>
/// <code>
/// reserve = expected ultimate * (1 - 1 / factor to ultimate)
/// </code>
/// <para>
/// The reported figure is used as it stands rather than being scaled. So a year whose
/// experience is genuinely light stays light in the reported part, and the estimate of the
/// part that has not emerged is not dragged along with it.
/// </para>
/// <para>
/// The trade is stated plainly: this method is only as good as the a priori. Where the triangle
/// is mature the chain ladder is better, because the data has more to say than the assumption
/// does -- and the two agree in the limit, since the unreported share goes to zero.
/// </para>
/// </remarks>
public sealed class BornhuetterFerguson
{
    private readonly LossTriangle _triangle;
    private readonly ChainLadder _chainLadder;
    private readonly double[] _expectedUltimate;

    /// <summary>
    /// Builds from an expected ultimate loss for each accident period.
    /// </summary>
    public BornhuetterFerguson(LossTriangle triangle, IEnumerable<double> expectedUltimates,
        double tailFactor = 1.0)
    {
        _triangle = triangle;
        _chainLadder = new ChainLadder(triangle, tailFactor);
        _expectedUltimate = expectedUltimates.ToArray();

        if (_expectedUltimate.Length != triangle.Periods)
        {
            throw new ArgumentException(
                $"{_expectedUltimate.Length} expected ultimates for {triangle.Periods} accident "
                + "periods", nameof(expectedUltimates));
        }
    }

    /// <summary>
    /// Builds from premium and an expected loss ratio, which is how the a priori is normally
    /// stated.
    /// </summary>
    public static BornhuetterFerguson FromLossRatio(LossTriangle triangle,
        IEnumerable<double> premiums, double expectedLossRatio, double tailFactor = 1.0)
        => new(triangle, premiums.Select(p => p * expectedLossRatio), tailFactor);

    /// <summary>The share of ultimate expected to have been reported by now.</summary>
    public double ReportedShare(int origin)
    {
        double toUltimate = _chainLadder.FactorToUltimate(_triangle.ObservedPeriods(origin) - 1);
        return toUltimate <= 0 ? 1 : 1 / toUltimate;
    }

    /// <summary>The a priori expected ultimate for an accident period.</summary>
    public double ExpectedUltimate(int origin) => _expectedUltimate[origin];

    /// <summary>The reserve: the unreported share of the a priori.</summary>
    public double Reserve(int origin) => _expectedUltimate[origin] * (1 - ReportedShare(origin));

    /// <summary>What has been reported, plus the reserve.</summary>
    public double Ultimate(int origin) => _triangle.Latest(origin) + Reserve(origin);

    public double TotalReserve => Enumerable.Range(0, _triangle.Periods).Sum(Reserve);

    public double TotalUltimate => Enumerable.Range(0, _triangle.Periods).Sum(Ultimate);

    public string Report()
    {
        var text = new StringBuilder();
        text.AppendLine("Bornhuetter-Ferguson");
        text.AppendLine();
        text.AppendLine($"{"origin",-12}{"latest",14}{"a priori",14}{"reported",10}"
            + $"{"BF reserve",14}{"CL reserve",14}");

        for (int origin = 0; origin < _triangle.Periods; origin++)
        {
            text.AppendLine($"{_triangle.Origins[origin],-12}{_triangle.Latest(origin),14:N0}"
                + $"{_expectedUltimate[origin],14:N0}{ReportedShare(origin),10:P0}"
                + $"{Reserve(origin),14:N0}{_chainLadder.Reserve(origin),14:N0}");
        }

        text.AppendLine(new string('-', 78));
        text.AppendLine($"{"total",-12}{_triangle.TotalReported,14:N0}"
            + $"{_expectedUltimate.Sum(),14:N0}{"",10}{TotalReserve,14:N0}"
            + $"{_chainLadder.TotalReserve,14:N0}");
        return text.ToString();
    }
}

/// <summary>
/// Cape Cod: Bornhuetter-Ferguson that works out its own a priori from the triangle.
/// </summary>
/// <remarks>
/// <para>
/// The weakness of Bornhuetter-Ferguson is that somebody has to supply an expected loss ratio,
/// and where that number comes from is often a pricing assumption made before the year began.
/// Cape Cod estimates it instead, from the triangle itself:
/// </para>
/// <code>
/// loss ratio = total reported / total premium weighted by how much of each year has emerged
/// </code>
/// <para>
/// Weighting the premium by the reported share is the whole idea. A year that is 20% developed
/// contributes 20% of its premium to the denominator, so it has a fifth of the influence of a
/// year that has finished -- which is exactly as much as its reported figure deserves.
/// </para>
/// <para>
/// The result sits between the chain ladder and Bornhuetter-Ferguson: it uses the data, like
/// the first, and it stops one thin diagonal from dominating, like the second. What it cannot
/// do is notice that rates changed. If the book was written at half the price three years ago,
/// a single loss ratio across all years is wrong, and no amount of weighting fixes it.
/// </para>
/// </remarks>
public sealed class CapeCod
{
    private readonly LossTriangle _triangle;
    private readonly ChainLadder _chainLadder;
    private readonly double[] _premiums;

    public CapeCod(LossTriangle triangle, IEnumerable<double> premiums, double tailFactor = 1.0)
    {
        _triangle = triangle;
        _chainLadder = new ChainLadder(triangle, tailFactor);
        _premiums = premiums.ToArray();

        if (_premiums.Length != triangle.Periods)
        {
            throw new ArgumentException(
                $"{_premiums.Length} premiums for {triangle.Periods} accident periods",
                nameof(premiums));
        }
        EstimatedLossRatio = EstimateLossRatio();
    }

    /// <summary>The loss ratio the triangle implies, weighted by how developed each year is.</summary>
    public double EstimatedLossRatio { get; }

    private double EstimateLossRatio()
    {
        double reported = 0;
        double usedPremium = 0;

        for (int origin = 0; origin < _triangle.Periods; origin++)
        {
            double toUltimate = _chainLadder.FactorToUltimate(_triangle.ObservedPeriods(origin) - 1);
            double share = toUltimate <= 0 ? 1 : 1 / toUltimate;

            reported += _triangle.Latest(origin);
            usedPremium += _premiums[origin] * share;
        }
        return usedPremium <= 0 ? 0 : reported / usedPremium;
    }

    public double ReportedShare(int origin)
    {
        double toUltimate = _chainLadder.FactorToUltimate(_triangle.ObservedPeriods(origin) - 1);
        return toUltimate <= 0 ? 1 : 1 / toUltimate;
    }

    public double Reserve(int origin)
        => _premiums[origin] * EstimatedLossRatio * (1 - ReportedShare(origin));

    public double Ultimate(int origin) => _triangle.Latest(origin) + Reserve(origin);

    public double TotalReserve => Enumerable.Range(0, _triangle.Periods).Sum(Reserve);

    public double TotalUltimate => Enumerable.Range(0, _triangle.Periods).Sum(Ultimate);

    public string Report()
    {
        var text = new StringBuilder();
        text.AppendLine($"Cape Cod (loss ratio estimated from the triangle: "
            + $"{EstimatedLossRatio:P1})");
        text.AppendLine();
        text.AppendLine($"{"origin",-12}{"premium",14}{"latest",14}{"reported",10}{"reserve",14}");

        for (int origin = 0; origin < _triangle.Periods; origin++)
        {
            text.AppendLine($"{_triangle.Origins[origin],-12}{_premiums[origin],14:N0}"
                + $"{_triangle.Latest(origin),14:N0}{ReportedShare(origin),10:P0}"
                + $"{Reserve(origin),14:N0}");
        }

        text.AppendLine(new string('-', 64));
        text.AppendLine($"{"total",-12}{_premiums.Sum(),14:N0}{_triangle.TotalReported,14:N0}"
            + $"{"",10}{TotalReserve,14:N0}");
        return text.ToString();
    }
}
