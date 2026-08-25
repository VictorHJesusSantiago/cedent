using System.Text;

namespace Cedent.Reserving;

/// <summary>
/// The chain ladder: the reserving method everything else is compared against.
/// </summary>
/// <remarks>
/// <para>
/// It assumes that how a year develops from one period to the next does not depend on which
/// year it is, estimates that development from the triangle, and applies it to the years that
/// have not finished. Two lines of arithmetic, and the great majority of general insurance
/// reserves in the world are set by it or by something that starts with it.
/// </para>
/// <para>
/// Its weakness is the newest accident period, where the estimate rests on one observation and
/// a factor that multiplies it many times over. A newest-year figure that is 40% of the total
/// reserve is a chain ladder telling you it does not know -- which is what
/// <see cref="BornhuetterFerguson"/> exists to address.
/// </para>
/// </remarks>
public sealed class ChainLadder
{
    private readonly LossTriangle _triangle;
    private readonly double[] _factors;
    private readonly double[][] _projected;

    /// <summary>A factor applied beyond the end of the triangle, for development not yet seen.</summary>
    public double TailFactor { get; }

    public ChainLadder(LossTriangle triangle, double tailFactor = 1.0)
    {
        if (tailFactor < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(tailFactor), tailFactor,
                "a tail factor below one would have claims developing downwards for ever");
        }

        _triangle = triangle;
        TailFactor = tailFactor;
        _factors = VolumeWeightedFactors(triangle);
        _projected = Project(triangle, _factors, tailFactor);
    }

    /// <summary>
    /// The volume-weighted age-to-age factors: the sum of the later column over the sum of the
    /// earlier one, restricted to the rows that have both.
    /// </summary>
    /// <remarks>
    /// Volume-weighted rather than a simple average of the individual ratios, and the difference
    /// is not cosmetic. A simple average gives a small accident year with an erratic ratio the
    /// same weight as a large one, and small years are erratic precisely because they are small.
    /// The volume weighting is also the estimator that Mack's variance formulas assume, so
    /// changing it here would quietly invalidate every standard error below.
    /// </remarks>
    private static double[] VolumeWeightedFactors(LossTriangle triangle)
    {
        int periods = triangle.Periods;
        double[] factors = new double[periods - 1];

        for (int d = 0; d < periods - 1; d++)
        {
            double numerator = 0;
            double denominator = 0;

            for (int origin = 0; origin < periods; origin++)
            {
                if (!triangle.IsObserved(origin, d + 1))
                {
                    continue;
                }
                numerator += triangle.Cumulative(origin, d + 1);
                denominator += triangle.Cumulative(origin, d);
            }

            factors[d] = denominator == 0 ? 1 : numerator / denominator;
        }
        return factors;
    }

    private static double[][] Project(LossTriangle triangle, double[] factors, double tailFactor)
    {
        int periods = triangle.Periods;
        double[][] projected = new double[periods][];

        for (int origin = 0; origin < periods; origin++)
        {
            projected[origin] = new double[periods + 1];

            for (int d = 0; d < periods; d++)
            {
                if (triangle.IsObserved(origin, d))
                {
                    projected[origin][d] = triangle.Cumulative(origin, d);
                }
                else
                {
                    projected[origin][d] = projected[origin][d - 1] * factors[d - 1];
                }
            }
            projected[origin][periods] = projected[origin][periods - 1] * tailFactor;
        }
        return projected;
    }

    /// <summary>The age-to-age development factors, one per step.</summary>
    public IReadOnlyList<double> DevelopmentFactors => _factors;

    /// <summary>
    /// The factor from a development period all the way to ultimate, tail included.
    /// </summary>
    public double FactorToUltimate(int development)
    {
        double product = TailFactor;
        for (int d = development; d < _factors.Length; d++)
        {
            product *= _factors[d];
        }
        return product;
    }

    /// <summary>The projected final cost of an accident period.</summary>
    public double Ultimate(int origin) => _projected[origin][_triangle.Periods];

    /// <summary>What is still to be paid on an accident period.</summary>
    public double Reserve(int origin) => Ultimate(origin) - _triangle.Latest(origin);

    public double TotalUltimate => Enumerable.Range(0, _triangle.Periods).Sum(Ultimate);

    public double TotalReserve => Enumerable.Range(0, _triangle.Periods).Sum(Reserve);

    /// <summary>The projected cumulative amount at any point, observed or not.</summary>
    public double Projected(int origin, int development) => _projected[origin][development];

    public string Report()
    {
        var text = new StringBuilder();
        text.AppendLine("chain ladder");
        text.AppendLine();
        text.Append($"{"development",-14}");
        for (int d = 0; d < _factors.Length; d++)
        {
            text.Append($"{d + 1}-{d + 2,-8}");
        }
        text.AppendLine();
        text.Append($"{"factor",-14}");
        foreach (double factor in _factors)
        {
            text.Append($"{factor,-10:F4}");
        }
        text.AppendLine();
        if (TailFactor != 1)
        {
            text.AppendLine($"tail factor   {TailFactor:F4}");
        }
        text.AppendLine();

        text.AppendLine($"{"origin",-12}{"latest",16}{"ultimate",16}{"reserve",16}");
        for (int origin = 0; origin < _triangle.Periods; origin++)
        {
            text.AppendLine($"{_triangle.Origins[origin],-12}{_triangle.Latest(origin),16:N0}"
                + $"{Ultimate(origin),16:N0}{Reserve(origin),16:N0}");
        }
        text.AppendLine(new string('-', 60));
        text.AppendLine($"{"total",-12}{_triangle.TotalReported,16:N0}"
            + $"{TotalUltimate,16:N0}{TotalReserve,16:N0}");
        return text.ToString();
    }
}
