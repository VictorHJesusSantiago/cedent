namespace Cedent.Simulation;

/// <summary>
/// A simulated loss distribution: the sorted outcomes of a Monte Carlo run, and the risk
/// measures read off them.
/// </summary>
/// <remarks>
/// <para>
/// Every number here carries sampling error, and the class says so. <see cref="StandardError"/>
/// and <see cref="ValueAtRiskStandardError"/> are not decoration -- a 99.5th percentile from
/// ten thousand paths is supported by fifty observations, and quoting it to the nearest pound
/// is a statement about the random number generator rather than about the risk.
/// </para>
/// </remarks>
public sealed class LossDistribution
{
    private readonly double[] _sorted;
    private readonly double _mean;
    private readonly double _variance;

    public LossDistribution(IReadOnlyCollection<double> outcomes)
    {
        if (outcomes.Count < 2)
        {
            throw new ArgumentException("a distribution needs at least two outcomes", nameof(outcomes));
        }

        _sorted = outcomes.ToArray();
        Array.Sort(_sorted);

        _mean = _sorted.Average();
        // The unbiased sample variance. With a million paths the correction is irrelevant and
        // it costs nothing; with the two hundred paths somebody will inevitably try, it is not.
        _variance = _sorted.Sum(x => (x - _mean) * (x - _mean)) / (_sorted.Length - 1);
    }

    public int Trials => _sorted.Length;

    public double Mean => _mean;

    public double Variance => _variance;

    public double StandardDeviation => Math.Sqrt(_variance);

    public double CoefficientOfVariation => StandardDeviation / Mean;

    public double Minimum => _sorted[0];

    public double Maximum => _sorted[^1];

    /// <summary>The standard error of the mean: how precisely this run pins the expected loss.</summary>
    public double StandardError => StandardDeviation / Math.Sqrt(Trials);

    /// <summary>Sample skewness, which for an insurance aggregate is always positive and
    /// usually large.</summary>
    public double Skewness
    {
        get
        {
            double sd = StandardDeviation;
            if (sd <= 0)
            {
                return 0;
            }
            double sum = _sorted.Sum(x => Math.Pow((x - _mean) / sd, 3));
            return sum / Trials;
        }
    }

    /// <summary>The proportion of years with no loss at all.</summary>
    public double ProbabilityOfNoLoss => (double)_sorted.Count(x => x <= 0) / Trials;

    /// <summary>
    /// The empirical quantile, interpolating between the two neighbouring outcomes.
    /// </summary>
    public double Quantile(double probability)
    {
        if (probability <= 0)
        {
            return _sorted[0];
        }
        if (probability >= 1)
        {
            return _sorted[^1];
        }

        double position = probability * (_sorted.Length - 1);
        int lower = (int)Math.Floor(position);
        double fraction = position - lower;

        return lower >= _sorted.Length - 1
            ? _sorted[^1]
            : _sorted[lower] + fraction * (_sorted[lower + 1] - _sorted[lower]);
    }

    /// <summary>Value at risk, which for a loss distribution is simply the quantile.</summary>
    public double ValueAtRisk(double probability) => Quantile(probability);

    /// <summary>
    /// Tail value at risk: the mean of the losses beyond the value at risk.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Preferred to value at risk by every modern solvency regime, and for a good reason: value
    /// at risk says where the threshold is and nothing whatever about what lies beyond it. Two
    /// portfolios can share a 99.5th percentile while one of them has a worst case twice the
    /// other's. Tail value at risk also behaves properly under diversification -- combining two
    /// books never makes it worse, which is not true of value at risk.
    /// </para>
    /// </remarks>
    public double TailValueAtRisk(double probability)
    {
        if (probability <= 0)
        {
            return Mean;
        }

        int firstInTail = (int)Math.Ceiling(probability * _sorted.Length);
        if (firstInTail >= _sorted.Length)
        {
            return _sorted[^1];
        }

        double sum = 0;
        for (int i = firstInTail; i < _sorted.Length; i++)
        {
            sum += _sorted[i];
        }
        return sum / (_sorted.Length - firstInTail);
    }

    /// <summary>How much worse the tail is than the threshold that defines it.</summary>
    public double TailSeverity(double probability)
    {
        double var = ValueAtRisk(probability);
        return var <= 0 ? 0 : TailValueAtRisk(probability) / var;
    }

    /// <summary>The probability that the loss exceeds a given amount.</summary>
    public double ExceedanceProbability(double loss)
    {
        int index = Array.BinarySearch(_sorted, loss);
        if (index < 0)
        {
            index = ~index;
        }
        else
        {
            while (index < _sorted.Length && _sorted[index] <= loss)
            {
                index++;
            }
        }
        return (double)(_sorted.Length - index) / _sorted.Length;
    }

    /// <summary>The average number of years between losses of this size or worse.</summary>
    public double ReturnPeriod(double loss)
    {
        double probability = ExceedanceProbability(loss);
        return probability <= 0 ? double.PositiveInfinity : 1 / probability;
    }

    /// <summary>The loss expected to be exceeded once every so many years.</summary>
    public double LossAtReturnPeriod(double years) => Quantile(1 - 1 / years);

    /// <summary>
    /// A rough standard error for a quantile estimate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The asymptotic result <c>sqrt(p(1-p)/n) / f(q)</c>, with the density estimated by a
    /// finite difference on the empirical quantile function. It matters because the number of
    /// observations actually supporting a tail quantile is tiny -- the 99.5th percentile of ten
    /// thousand paths rests on fifty of them -- and the point estimate looks exactly as precise
    /// as the mean does.
    /// </para>
    /// </remarks>
    public double ValueAtRiskStandardError(double probability)
    {
        if (probability <= 0 || probability >= 1)
        {
            return double.NaN;
        }

        // The window has to shrink as the probability approaches either end, or it runs off
        // the distribution: at the 99.5th percentile a flat window of half a per cent reaches
        // past the last observation, the finite difference picks up the single worst simulated
        // year, and the density comes out near zero. The standard error then comes back larger
        // than the quantile it is attached to -- an alarming number, produced entirely by the
        // estimator, in exactly the tail somebody is asking about.
        double window = Math.Max(1.0 / Trials, Math.Min(0.005, Math.Min(probability, 1 - probability) / 2));

        double lower = Quantile(probability - window);
        double upper = Quantile(probability + window);

        double density = (2 * window) / Math.Max(upper - lower, 1e-12);
        return Math.Sqrt(probability * (1 - probability) / Trials) / density;
    }

    /// <summary>The aggregate loss retained after an aggregate deductible and limit.</summary>
    public LossDistribution ApplyAggregateTerms(double deductible, double limit)
        => new(_sorted.Select(x => Math.Min(Math.Max(x - deductible, 0), limit)).ToArray());

    /// <summary>The raw outcomes, sorted.</summary>
    public IReadOnlyList<double> Outcomes => _sorted;

    public string Summary(string label = "aggregate loss")
    {
        return string.Join(Environment.NewLine,
        [
            $"{label} over {Trials:N0} simulated years",
            $"  mean             {Mean,16:N0}   +/- {StandardError:N0} (one standard error)",
            $"  standard dev.    {StandardDeviation,16:N0}   (cv {CoefficientOfVariation:F3})",
            $"  skewness         {Skewness,16:F3}",
            $"  median           {Quantile(0.5),16:N0}",
            $"  75th percentile  {Quantile(0.75),16:N0}",
            $"  95th percentile  {Quantile(0.95),16:N0}",
            $"  99th percentile  {Quantile(0.99),16:N0}   +/- {ValueAtRiskStandardError(0.99):N0}",
            $"  99.5th (VaR)     {ValueAtRisk(0.995),16:N0}   +/- {ValueAtRiskStandardError(0.995):N0}",
            $"  99.5th (TVaR)    {TailValueAtRisk(0.995),16:N0}",
            $"  worst simulated  {Maximum,16:N0}",
        ]);
    }
}
