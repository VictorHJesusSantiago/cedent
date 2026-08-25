using System.Text;

namespace Cedent.Reserving;

/// <summary>
/// Mack's standard error of the chain ladder reserve.
/// </summary>
/// <remarks>
/// <para>
/// A chain ladder reserve is a point estimate with nothing attached, and a point estimate is
/// not what anybody actually needs. Mack (1993) showed that the chain ladder can be given a
/// standard error without assuming a distribution for the claims at all -- only that the
/// development factors have a constant mean and a variance proportional to the cumulative
/// amount so far.
/// </para>
/// <h2>Two sources of error, not one</h2>
/// <para>
/// The variance of the reserve splits into
/// </para>
/// <list type="bullet">
///   <item><b>process error</b> -- claims are random, and would not develop exactly on the
///   factors even if the factors were known exactly; and</item>
///   <item><b>parameter error</b> -- the factors were estimated from the same small triangle,
///   and are themselves uncertain.</item>
/// </list>
/// <para>
/// Both terms appear in the formula below, and the second is the one that is easy to forget.
/// Leaving it out understates the uncertainty most for the newest accident year -- exactly the
/// year whose reserve is least well known.
/// </para>
/// <h2>Correlation between accident years</h2>
/// <para>
/// The total is <em>not</em> the square root of the sum of the squares. The accident years
/// share the estimated development factors, so their errors move together, and the cross terms
/// are substantial -- some fifteen per cent of the total standard error on a typical triangle.
/// Adding the years in quadrature, which is the obvious thing to do, understates the
/// uncertainty of the total.
/// </para>
/// </remarks>
public sealed class MackChainLadder
{
    private readonly LossTriangle _triangle;
    private readonly ChainLadder _chainLadder;
    private readonly double[] _factors;
    private readonly double[] _sigmaSquared;
    private readonly double[] _columnTotals;
    private readonly double[] _standardErrors;

    public MackChainLadder(LossTriangle triangle)
    {
        _triangle = triangle;
        _chainLadder = new ChainLadder(triangle);
        _factors = _chainLadder.DevelopmentFactors.ToArray();

        _sigmaSquared = EstimateSigmaSquared();
        _columnTotals = ColumnTotals();
        _standardErrors = StandardErrorsByOrigin();
        TotalStandardError = CombinedStandardError();
    }

    public ChainLadder Deterministic => _chainLadder;

    /// <summary>
    /// The variance parameter for each development step.
    /// </summary>
    /// <remarks>
    /// The last one cannot be estimated -- there is only a single observation for the final
    /// step, and a variance needs two. Mack's extrapolation is used: take the smaller of the
    /// previous two, and of the value the previous two would extrapolate to. It is arbitrary,
    /// and Mack says so; it also barely moves the total, because the last step contributes
    /// almost nothing.
    /// </remarks>
    private double[] EstimateSigmaSquared()
    {
        int periods = _triangle.Periods;
        double[] sigma = new double[periods - 1];

        for (int d = 0; d < periods - 1; d++)
        {
            int observations = 0;
            double weighted = 0;

            for (int origin = 0; origin < periods; origin++)
            {
                if (!_triangle.IsObserved(origin, d + 1))
                {
                    continue;
                }
                double earlier = _triangle.Cumulative(origin, d);
                double later = _triangle.Cumulative(origin, d + 1);
                if (earlier <= 0)
                {
                    continue;
                }

                double residual = later / earlier - _factors[d];
                weighted += earlier * residual * residual;
                observations++;
            }

            sigma[d] = observations > 1 ? weighted / (observations - 1) : double.NaN;
        }

        if (sigma.Length >= 3 && double.IsNaN(sigma[^1]))
        {
            double last = sigma[^2];
            double secondLast = sigma[^3];
            sigma[^1] = Math.Min(
                secondLast <= 0 ? last : last * last / secondLast,
                Math.Min(secondLast, last));
        }
        else if (sigma.Length >= 1 && double.IsNaN(sigma[^1]))
        {
            sigma[^1] = 0;
        }
        return sigma;
    }

    /// <summary>The sum of each column over the rows that also have the next column.</summary>
    private double[] ColumnTotals()
    {
        int periods = _triangle.Periods;
        double[] totals = new double[periods - 1];

        for (int d = 0; d < periods - 1; d++)
        {
            double sum = 0;
            for (int origin = 0; origin < periods; origin++)
            {
                if (_triangle.IsObserved(origin, d + 1))
                {
                    sum += _triangle.Cumulative(origin, d);
                }
            }
            totals[d] = sum;
        }
        return totals;
    }

    /// <summary>
    /// The standard error of each accident year's reserve.
    /// </summary>
    /// <remarks>
    /// <code>
    /// mse(R_i) = C_i,n^2 * sum over k of (sigma_k^2 / f_k^2) * (1/C_i,k + 1/S_k)
    /// </code>
    /// The first term inside the bracket is process error -- it uses this year's own volume --
    /// and the second is parameter error, which uses the volume of the whole column that the
    /// factor was estimated from. That is why a large accident year does not have a
    /// proportionally large error: the parameter part is shared.
    /// </remarks>
    private double[] StandardErrorsByOrigin()
    {
        int periods = _triangle.Periods;
        double[] errors = new double[periods];

        for (int origin = 0; origin < periods; origin++)
        {
            int observed = _triangle.ObservedPeriods(origin);
            if (observed >= periods)
            {
                errors[origin] = 0;      // this year is finished; nothing left to be wrong about
                continue;
            }

            double ultimate = _chainLadder.Ultimate(origin);
            double total = 0;

            for (int k = observed - 1; k < periods - 1; k++)
            {
                double projected = _chainLadder.Projected(origin, k);
                if (projected <= 0 || _factors[k] <= 0)
                {
                    continue;
                }
                total += _sigmaSquared[k] / (_factors[k] * _factors[k])
                         * (1 / projected + 1 / _columnTotals[k]);
            }
            errors[origin] = ultimate * Math.Sqrt(Math.Max(0, total));
        }
        return errors;
    }

    /// <summary>
    /// The standard error of the total, including the covariance between accident years.
    /// </summary>
    /// <remarks>
    /// <code>
    /// mse(R) = sum of mse(R_i) + 2 * sum over i&lt;j of C_i,n C_j,n sum_k (sigma_k^2/f_k^2)/S_k
    /// </code>
    /// The cross term exists because every accident year is projected with the same estimated
    /// factors. If a factor is too high, it is too high for all of them at once -- so the
    /// errors are positively correlated and the total is worse than adding them in quadrature.
    /// </remarks>
    private double CombinedStandardError()
    {
        int periods = _triangle.Periods;
        double total = _standardErrors.Sum(e => e * e);

        for (int i = 0; i < periods; i++)
        {
            int observedI = _triangle.ObservedPeriods(i);
            if (observedI >= periods)
            {
                continue;
            }

            for (int j = i + 1; j < periods; j++)
            {
                int observedJ = _triangle.ObservedPeriods(j);
                if (observedJ >= periods)
                {
                    continue;
                }

                // The shared factors start where the later of the two years stops being
                // observed -- before that, the two are not yet using the same estimates.
                int from = Math.Max(observedI, observedJ) - 1;
                double shared = 0;

                for (int k = from; k < periods - 1; k++)
                {
                    if (_factors[k] <= 0 || _columnTotals[k] <= 0)
                    {
                        continue;
                    }
                    shared += _sigmaSquared[k] / (_factors[k] * _factors[k]) / _columnTotals[k];
                }

                total += 2 * _chainLadder.Ultimate(i) * _chainLadder.Ultimate(j) * shared;
            }
        }
        return Math.Sqrt(Math.Max(0, total));
    }

    public double StandardError(int origin) => _standardErrors[origin];

    public double TotalStandardError { get; }

    public double TotalReserve => _chainLadder.TotalReserve;

    /// <summary>The standard error as a proportion of the reserve it attaches to.</summary>
    public double CoefficientOfVariation(int origin)
    {
        double reserve = _chainLadder.Reserve(origin);
        return reserve <= 0 ? 0 : _standardErrors[origin] / reserve;
    }

    public double TotalCoefficientOfVariation => TotalStandardError / TotalReserve;

    /// <summary>
    /// A reserve range, on a lognormal reading of the reserve distribution.
    /// </summary>
    /// <remarks>
    /// Mack's result gives a mean and a standard error and no distribution. A lognormal is the
    /// conventional shape to hang on them -- reserves are positive and right-skewed -- and the
    /// upper end of the range is where that assumption bites, so the choice is stated rather
    /// than buried.
    /// </remarks>
    public (double Lower, double Upper) ReserveRange(double confidence = 0.75)
    {
        double mean = TotalReserve;
        double cv = TotalCoefficientOfVariation;

        double sigmaSquared = Math.Log(1 + cv * cv);
        double sigma = Math.Sqrt(sigmaSquared);
        double mu = Math.Log(mean) - sigmaSquared / 2;

        double lowerProbability = (1 - confidence) / 2;
        return (
            Math.Exp(mu + sigma * Numerics.SpecialFunctions.NormalQuantile(lowerProbability)),
            Math.Exp(mu + sigma * Numerics.SpecialFunctions.NormalQuantile(1 - lowerProbability)));
    }

    public string Report()
    {
        var text = new StringBuilder();
        text.AppendLine("chain ladder with Mack standard errors");
        text.AppendLine();
        text.AppendLine($"{"origin",-12}{"latest",15}{"ultimate",15}{"reserve",15}"
            + $"{"std error",15}{"cv",9}");

        for (int origin = 0; origin < _triangle.Periods; origin++)
        {
            text.AppendLine($"{_triangle.Origins[origin],-12}{_triangle.Latest(origin),15:N0}"
                + $"{_chainLadder.Ultimate(origin),15:N0}{_chainLadder.Reserve(origin),15:N0}"
                + $"{_standardErrors[origin],15:N0}{CoefficientOfVariation(origin),9:P0}");
        }

        text.AppendLine(new string('-', 81));
        text.AppendLine($"{"total",-12}{_triangle.TotalReported,15:N0}"
            + $"{_chainLadder.TotalUltimate,15:N0}{TotalReserve,15:N0}"
            + $"{TotalStandardError,15:N0}{TotalCoefficientOfVariation,9:P0}");

        double quadrature = Math.Sqrt(_standardErrors.Sum(e => e * e));
        text.AppendLine();
        text.AppendLine($"adding the years in quadrature would give {quadrature:N0}; the years "
            + "share their");
        text.AppendLine($"development factors, so the correlation adds another "
            + $"{TotalStandardError - quadrature:N0}.");

        (double lower, double upper) = ReserveRange(0.75);
        text.AppendLine($"a 75% lognormal range for the total: {lower:N0} to {upper:N0}");
        return text.ToString();
    }
}
