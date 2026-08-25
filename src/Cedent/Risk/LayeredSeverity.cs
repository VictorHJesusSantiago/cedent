using Cedent.Distributions;
using Cedent.Numerics;

namespace Cedent.Risk;

/// <summary>
/// A severity distribution seen through a deductible and a limit: <c>min(max(X - d, 0), l)</c>.
/// </summary>
/// <remarks>
/// <para>
/// This is the single most reused shape in insurance. A policy deductible, a policy limit, a
/// self-insured retention, a reinsurance layer and a franchise are all this transformation with
/// different numbers, so implementing it once as a decorator means everything downstream --
/// the Panjer recursion, the simulation, the rating engine -- works on a layered risk without
/// knowing that it is one.
/// </para>
/// <h2>The atom at zero</h2>
/// <para>
/// A claim below the deductible becomes a loss of zero rather than disappearing. That is
/// deliberate, and it is one of two consistent conventions:
/// </para>
/// <list type="number">
///   <item>keep the ground-up claim count and let the severity have a probability mass at
///   zero -- what this class does;</item>
///   <item>thin the claim count by the probability of piercing the deductible, and use the
///   severity conditional on piercing it.</item>
/// </list>
/// <para>
/// They give the same aggregate distribution. Mixing them does not: using ground-up frequency
/// with conditional severity overstates the expected loss by exactly the reciprocal of the
/// exceedance probability, which for a high deductible is not a small factor. The first is
/// chosen here because it keeps the claim count meaning the same thing everywhere.
/// </para>
/// </remarks>
public sealed class LayeredSeverity : ISeverityDistribution
{
    public ISeverityDistribution Underlying { get; }

    /// <summary>The deductible, or a reinsurance attachment point.</summary>
    public double Attachment { get; }

    /// <summary>The width of the layer. Positive infinity for an unlimited cover.</summary>
    public double Limit { get; }

    public LayeredSeverity(ISeverityDistribution underlying, double attachment, double limit)
    {
        if (attachment < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attachment), attachment,
                "an attachment point cannot be negative");
        }
        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "a limit must be positive");
        }
        Underlying = underlying;
        Attachment = attachment;
        Limit = limit;
    }

    public string Name => double.IsPositiveInfinity(Limit)
        ? $"{Underlying.Name} xs {Attachment:N0}"
        : $"{Underlying.Name} {Limit:N0} xs {Attachment:N0}";

    /// <summary>The chance that a claim reaches the layer at all.</summary>
    public double HitProbability => Underlying.Survival(Attachment);

    /// <summary>The chance that a claim exhausts the layer completely.</summary>
    public double ExhaustionProbability =>
        double.IsPositiveInfinity(Limit) ? 0 : Underlying.Survival(Attachment + Limit);

    public double Mean => Underlying.LayerExpectedValue(Attachment, Limit);

    /// <remarks>
    /// From <c>E[Y^2] = 2 * integral of y * S_Y(y)</c>, evaluated numerically. There is no
    /// closed form for a general layered severity, and the integral is well behaved on a
    /// bounded layer -- unlike the underlying second moment, which for a Pareto with alpha
    /// below two does not exist at all while the layer's does.
    /// </remarks>
    public double Variance
    {
        get
        {
            double mean = Mean;
            double secondMoment = SecondMoment();
            return Math.Max(0, secondMoment - mean * mean);
        }
    }

    private double SecondMoment()
    {
        double upper = double.IsPositiveInfinity(Limit)
            ? Math.Max(Underlying.Quantile(1 - 1e-12) - Attachment, 1)
            : Limit;

        const int panels = 20_000;
        double step = upper / panels;
        double total = 0;

        // Simpson's rule on 2 * y * S(a + y). The integrand vanishes at y = 0, which removes
        // the only place the survival function is awkward.
        for (int i = 0; i <= panels; i++)
        {
            double y = i * step;
            double weight = i == 0 || i == panels ? 1 : i % 2 == 0 ? 2 : 4;
            total += weight * 2 * y * Underlying.Survival(Attachment + y);
        }
        return total * step / 3;
    }

    public double Density(double x)
    {
        if (x <= 0 || x > Limit)
        {
            return 0;
        }
        return Underlying.Density(Attachment + x);
    }

    public double Cdf(double x)
    {
        if (x < 0)
        {
            return 0;
        }
        if (x >= Limit)
        {
            return 1;
        }
        return Underlying.Cdf(Attachment + x);
    }

    public double Survival(double x)
    {
        if (x < 0)
        {
            return 1;
        }
        if (x >= Limit)
        {
            return 0;
        }
        return Underlying.Survival(Attachment + x);
    }

    public double Quantile(double probability)
    {
        if (probability <= Cdf(0))
        {
            return 0;
        }
        if (double.IsPositiveInfinity(Limit))
        {
            return Math.Max(0, Underlying.Quantile(probability) - Attachment);
        }
        if (probability >= 1 - ExhaustionProbability)
        {
            return Limit;
        }
        return Math.Min(Limit, Math.Max(0, Underlying.Quantile(probability) - Attachment));
    }

    public double Sample(RandomSource random)
    {
        double ground = Underlying.Sample(random);
        return Math.Min(Math.Max(ground - Attachment, 0), Limit);
    }

    public double LimitedExpectedValue(double limit)
    {
        if (limit <= 0)
        {
            return 0;
        }
        double effective = Math.Min(limit, Limit);
        return Underlying.LimitedExpectedValue(Attachment + effective)
               - Underlying.LimitedExpectedValue(Attachment);
    }
}
