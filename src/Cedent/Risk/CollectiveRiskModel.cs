using Cedent.Distributions;
using Cedent.Numerics;

namespace Cedent.Risk;

/// <summary>
/// The collective risk model: a random number of claims, each of a random size.
/// </summary>
/// <remarks>
/// <para>
/// The aggregate loss <c>S = X1 + ... + XN</c>, where <c>N</c> is itself random. Almost all of
/// general insurance is this model with different distributions plugged into it.
/// </para>
/// <para>
/// The two moments below are exact, and they are the reason this class exists as more than a
/// simulation wrapper. <c>E[S] = E[N] E[X]</c> is the obvious one. The variance is not:
/// </para>
/// <code>
/// Var[S] = E[N] Var[X] + Var[N] E[X]^2
/// </code>
/// <para>
/// It has two terms because there are two independent sources of uncertainty -- how many claims
/// arrive, and how large each one is -- and for a portfolio with heavy severity the second term
/// usually dominates. Writing <c>Var[S] = E[N] Var[X]</c>, which is what treating the count as
/// fixed amounts to, understates the spread of the annual result substantially. These formulas
/// are also what the Monte Carlo engine is checked against, so an error here would be an error
/// in the referee.
/// </para>
/// </remarks>
public sealed class CollectiveRiskModel
{
    public IFrequencyDistribution Frequency { get; }

    public ISeverityDistribution Severity { get; }

    /// <summary>A name for reports.</summary>
    public string Label { get; }

    public CollectiveRiskModel(
        IFrequencyDistribution frequency, ISeverityDistribution severity, string label = "portfolio")
    {
        Frequency = frequency;
        Severity = severity;
        Label = label;
    }

    /// <summary>
    /// Wraps the severity in a per-claim deductible and limit, keeping the claim count as it is.
    /// </summary>
    public CollectiveRiskModel WithPerClaimTerms(double deductible, double limit)
        => new(Frequency, new LayeredSeverity(Severity, deductible, limit), Label);

    /// <summary><c>E[S] = E[N] E[X]</c>.</summary>
    public double ExpectedLoss => Frequency.Mean * Severity.Mean;

    /// <summary><c>Var[S] = E[N] Var[X] + Var[N] E[X]^2</c>.</summary>
    public double VarianceOfLoss
    {
        get
        {
            double severityMean = Severity.Mean;
            return Frequency.Mean * Severity.Variance
                   + Frequency.Variance * severityMean * severityMean;
        }
    }

    public double StandardDeviationOfLoss => Math.Sqrt(VarianceOfLoss);

    /// <summary>
    /// The coefficient of variation of the annual loss -- the single most useful summary of how
    /// volatile a book is, and the number that decides how much capital it needs.
    /// </summary>
    public double CoefficientOfVariation => StandardDeviationOfLoss / ExpectedLoss;

    /// <summary>
    /// How much of the variance comes from not knowing the claim count, as against not knowing
    /// the claim sizes.
    /// </summary>
    /// <remarks>
    /// Worth reporting rather than hiding, because the two are reduced by different things.
    /// Process variance from the count falls as the book grows; variance from severity does not
    /// fall nearly as fast when the severity is heavy-tailed, and that is why a large book of
    /// liability risks still needs reinsurance.
    /// </remarks>
    public double FrequencyShareOfVariance
    {
        get
        {
            double severityMean = Severity.Mean;
            double fromFrequency = Frequency.Variance * severityMean * severityMean;
            return fromFrequency / VarianceOfLoss;
        }
    }

    /// <summary>One year: draws a claim count, then that many claim sizes.</summary>
    public double SampleAggregate(RandomSource random)
    {
        int count = Frequency.Sample(random);
        double total = 0;
        for (int i = 0; i < count; i++)
        {
            total += Severity.Sample(random);
        }
        return total;
    }

    /// <summary>One year, keeping the individual claims -- for anything that treats them
    /// separately, such as a per-risk reinsurance treaty.</summary>
    public double[] SampleClaims(RandomSource random)
    {
        int count = Frequency.Sample(random);
        double[] claims = new double[count];
        for (int i = 0; i < count; i++)
        {
            claims[i] = Severity.Sample(random);
        }
        return claims;
    }

    public string Summary() => string.Join(Environment.NewLine,
    [
        $"{Label}",
        $"  frequency        {Frequency.Name}, mean {Frequency.Mean:N2}, "
            + $"dispersion {Frequency.DispersionRatio():F2}",
        $"  severity         {Severity.Name}, mean {Severity.Mean:N0}, "
            + $"cv {Severity.CoefficientOfVariation():F2}",
        $"  expected loss    {ExpectedLoss:N0}",
        $"  standard dev.    {StandardDeviationOfLoss:N0}  (cv {CoefficientOfVariation:F3})",
        $"  variance from    {FrequencyShareOfVariance:P1} frequency, "
            + $"{1 - FrequencyShareOfVariance:P1} severity",
    ]);
}
