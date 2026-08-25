using Cedent.Numerics;

namespace Cedent.Distributions;

/// <summary>
/// A severity distribution: how large a single claim is, given that one has happened.
/// </summary>
/// <remarks>
/// <para>
/// The interface is deliberately small -- the quantities that every distribution has to define
/// for itself. Everything derivable from them lives in <see cref="Severity"/> as extension
/// methods rather than as default interface members, so that it is reachable from a concrete
/// type and not only through the interface. A caller holding a <c>Pareto</c> should be able to
/// ask it for a layer cost without first casting it to something else.
/// </para>
/// <para>
/// <see cref="LimitedExpectedValue"/> is the member that earns its place. It is
/// <c>E[min(X, d)]</c>, and almost every structure in insurance is a difference of two of them:
/// a deductible, a policy limit, a reinsurance layer, a franchise. Having it in closed form
/// means a layer can be priced exactly rather than simulated -- which is faster, and, far more
/// usefully, gives the simulation something to be checked against.
/// </para>
/// </remarks>
public interface ISeverityDistribution
{
    string Name { get; }

    /// <summary>The expected size of a claim. Infinite for a Pareto with alpha at or below one.</summary>
    double Mean { get; }

    double Variance { get; }

    double Density(double x);

    double Cdf(double x);

    /// <summary>
    /// The survival function.
    /// </summary>
    /// <remarks>
    /// On the interface rather than derived, because in the far tail <c>1 - Cdf(x)</c> loses
    /// every significant digit to cancellation, and each distribution knows how to avoid that
    /// for itself.
    /// </remarks>
    double Survival(double x);

    double Quantile(double probability);

    double Sample(RandomSource random);

    /// <summary>
    /// <c>E[min(X, limit)]</c> -- the expected claim after a limit is applied.
    /// </summary>
    double LimitedExpectedValue(double limit);
}

/// <summary>
/// The quantities that follow from a severity distribution rather than defining it.
/// </summary>
public static class Severity
{
    public static double StandardDeviation(this ISeverityDistribution severity)
        => Math.Sqrt(severity.Variance);

    /// <summary>The coefficient of variation, which is how actuaries usually talk about spread.</summary>
    public static double CoefficientOfVariation(this ISeverityDistribution severity)
        => severity.StandardDeviation() / severity.Mean;

    /// <summary>
    /// <c>E[(X - deductible)+]</c> -- the expected cost above a deductible, counting the
    /// claims that never reach it as zero.
    /// </summary>
    /// <remarks>
    /// This is the insurer's cost per claim occurrence, not the average of the claims that
    /// pierce the deductible. The two differ by the probability of piercing it, and confusing
    /// them overstates a high-deductible programme substantially.
    /// </remarks>
    public static double ExcessExpectedValue(this ISeverityDistribution severity, double deductible)
        => deductible <= 0 ? severity.Mean : severity.Mean - severity.LimitedExpectedValue(deductible);

    /// <summary>
    /// The expected cost of a layer of width <paramref name="limit"/> above
    /// <paramref name="attachment"/> -- what reinsurers write as "limit xs attachment".
    /// </summary>
    public static double LayerExpectedValue(
        this ISeverityDistribution severity, double attachment, double limit)
    {
        if (limit <= 0)
        {
            return 0;
        }
        if (double.IsPositiveInfinity(limit))
        {
            return severity.ExcessExpectedValue(attachment);
        }
        return severity.LimitedExpectedValue(attachment + limit)
               - severity.LimitedExpectedValue(Math.Max(0, attachment));
    }

    /// <summary>
    /// The probability that a claim reaches into a layer at all.
    /// </summary>
    /// <remarks>
    /// Distinct from the layer's cost and needed alongside it. A layer with a small expected
    /// cost because it is rarely touched is a very different proposition from one with the same
    /// cost because it is often touched for a little, and the difference decides how a
    /// reinsurer prices the volatility on top of the expected loss.
    /// </remarks>
    public static double LayerHitProbability(this ISeverityDistribution severity, double attachment)
        => severity.Survival(Math.Max(0, attachment));
}

/// <summary>
/// A frequency distribution: how many claims arrive in a period.
/// </summary>
/// <remarks>
/// <para>
/// Supported on the non-negative integers, and in practice always a member of the
/// <c>(a, b, 0)</c> class -- Poisson, binomial, negative binomial -- which is not a
/// coincidence. Those three are exactly the distributions whose probabilities satisfy
/// <c>p(k) = (a + b/k) p(k-1)</c>, and that recurrence is what makes Panjer's algorithm work.
/// </para>
/// <para>
/// Panjer computes the exact distribution of the aggregate loss without simulating anything.
/// It is why <see cref="PanjerA"/> and <see cref="PanjerB"/> are on this interface rather than
/// buried in one implementation: the exact answer is the thing the Monte Carlo engine is
/// tested against.
/// </para>
/// </remarks>
public interface IFrequencyDistribution
{
    string Name { get; }

    double Mean { get; }

    double Variance { get; }

    double Probability(int count);

    double Cdf(int count);

    int Sample(RandomSource random);

    /// <summary>The <c>a</c> of the <c>(a, b, 0)</c> recurrence, or NaN if there is none.</summary>
    double PanjerA { get; }

    /// <summary>The <c>b</c> of the <c>(a, b, 0)</c> recurrence, or NaN if there is none.</summary>
    double PanjerB { get; }
}

/// <summary>Quantities derived from a frequency distribution.</summary>
public static class Frequency
{
    public static double StandardDeviation(this IFrequencyDistribution frequency)
        => Math.Sqrt(frequency.Variance);

    /// <summary>
    /// Variance over mean. Below one the counts are more regular than Poisson, above one more
    /// clustered -- and real insurance portfolios are almost always above one, because exposure
    /// is heterogeneous and weather does not arrive independently.
    /// </summary>
    public static double DispersionRatio(this IFrequencyDistribution frequency)
        => frequency.Variance / frequency.Mean;

    /// <summary>Whether Panjer's recursion applies, which is to say whether this is
    /// in the <c>(a, b, 0)</c> class.</summary>
    public static bool SupportsPanjer(this IFrequencyDistribution frequency)
        => !double.IsNaN(frequency.PanjerA) && !double.IsNaN(frequency.PanjerB);
}
