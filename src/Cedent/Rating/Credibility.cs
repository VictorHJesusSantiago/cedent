namespace Cedent.Rating;

/// <summary>
/// Credibility theory: how much to believe a risk's own experience, and how much the book's.
/// </summary>
/// <remarks>
/// <para>
/// A fleet of four hundred vehicles that had a good year is probably a good fleet. A fleet of
/// three that had a good year is probably a fleet of three. Credibility is the arithmetic of
/// that sentence: the rate charged is a weighted average of what the risk's own experience says
/// and what the whole book says, and the weight is decided by how much the experience could
/// plausibly be luck.
/// </para>
/// <code>
/// rate = Z * own experience + (1 - Z) * book rate
/// </code>
/// <para>
/// Both methods below produce that <c>Z</c>. They differ entirely in where the number comes
/// from, and it matters which is used.
/// </para>
/// </remarks>
public static class Credibility
{
    /// <summary>
    /// Limited fluctuation, or "classical", credibility: <c>Z = sqrt(n / n_full)</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The older method and by far the more common in practice, because it needs nothing but a
    /// claim count and a table. Its standard is the number of claims at which the observed
    /// frequency would be within <c>k</c> of the true one with probability <c>p</c>: for the
    /// traditional 90% within 5%, that is 1,082 claims.
    /// </para>
    /// <para>
    /// The square root is not derived from anything. It is a smoothing convention chosen so
    /// that credibility rises gradually rather than jumping from zero to one at the standard,
    /// and it has no optimality property whatever -- which is exactly what
    /// <see cref="BuhlmannStraub"/> supplies and this does not.
    /// </para>
    /// </remarks>
    public static double LimitedFluctuation(double observedClaims, double fullCredibilityStandard)
    {
        if (fullCredibilityStandard <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fullCredibilityStandard),
                fullCredibilityStandard, "the standard must be positive");
        }
        return Math.Min(1, Math.Sqrt(Math.Max(0, observedClaims) / fullCredibilityStandard));
    }

    /// <summary>
    /// The number of claims for full credibility, at a given tolerance and confidence.
    /// </summary>
    /// <remarks>
    /// <c>(z / k)^2</c> for pure frequency. The traditional 1,082 comes out of 90% confidence
    /// within 5%. Adding severity variation raises it substantially -- a book with a severity
    /// coefficient of variation of two needs five times as many claims, which is why full
    /// credibility on a liability account is rare.
    /// </remarks>
    public static double FullCredibilityStandard(double tolerance = 0.05, double confidence = 0.90,
        double severityCoefficientOfVariation = 0)
    {
        double z = Numerics.SpecialFunctions.NormalQuantile(1 - (1 - confidence) / 2);
        double baseStandard = Math.Pow(z / tolerance, 2);
        return baseStandard * (1 + severityCoefficientOfVariation * severityCoefficientOfVariation);
    }

    /// <summary>
    /// Bühlmann-Straub credibility, which derives the weight instead of choosing it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The weight that minimises the expected squared error, given two quantities estimated from
    /// the book:
    /// </para>
    /// <list type="bullet">
    ///   <item><b>expected process variance</b> -- how much a single risk's result bounces
    ///   around its own true mean; and</item>
    ///   <item><b>variance of hypothetical means</b> -- how much risks genuinely differ from
    ///   each other.</item>
    /// </list>
    /// <code>
    /// Z = n / (n + k),  where k = expected process variance / variance of hypothetical means
    /// </code>
    /// <para>
    /// The ratio is the whole story. If risks are all much the same, the variance of
    /// hypothetical means is small, <c>k</c> is large, and nobody's experience is worth much --
    /// correctly, because there is nothing to distinguish. If they differ wildly, <c>k</c> is
    /// small and even a little experience is informative. A book where every risk is identical
    /// gives every risk zero credibility, which is the right answer and one that limited
    /// fluctuation cannot reach.
    /// </para>
    /// </remarks>
    public static double BuhlmannStraub(double exposure, double expectedProcessVariance,
        double varianceOfHypotheticalMeans)
    {
        if (varianceOfHypotheticalMeans <= 0)
        {
            // The risks are indistinguishable, so their own experience says nothing about them.
            return 0;
        }
        double k = expectedProcessVariance / varianceOfHypotheticalMeans;
        return exposure / (exposure + k);
    }

    /// <summary>
    /// Estimates the two Bühlmann-Straub variance components from a book of risks.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The standard unbiased estimators. The variance of hypothetical means is the total
    /// variation between risks <em>minus</em> the part explained by ordinary process noise --
    /// which is why it can come out negative on a small or homogeneous book. That is not a bug
    /// and it is not rounding: it means the observed differences between risks are no larger
    /// than luck would produce, and the honest response is a credibility of zero rather than a
    /// negative variance quietly turned positive.
    /// </para>
    /// </remarks>
    public static (double ExpectedProcessVariance, double VarianceOfHypotheticalMeans)
        EstimateComponents(IReadOnlyList<IReadOnlyList<double>> observationsByRisk)
    {
        int risks = observationsByRisk.Count;
        if (risks < 2)
        {
            throw new ArgumentException("estimating between-risk variance needs at least two risks",
                nameof(observationsByRisk));
        }

        double withinSum = 0;
        int withinDegrees = 0;
        var riskMeans = new double[risks];
        int totalObservations = 0;

        for (int i = 0; i < risks; i++)
        {
            IReadOnlyList<double> observations = observationsByRisk[i];
            if (observations.Count < 2)
            {
                throw new ArgumentException(
                    $"risk {i} has {observations.Count} observation(s); a within-risk variance "
                    + "needs at least two", nameof(observationsByRisk));
            }

            riskMeans[i] = observations.Average();
            withinSum += observations.Sum(x => (x - riskMeans[i]) * (x - riskMeans[i]));
            withinDegrees += observations.Count - 1;
            totalObservations += observations.Count;
        }

        double expectedProcessVariance = withinSum / withinDegrees;

        double overallMean = riskMeans.Average();
        double betweenSum = riskMeans.Sum(m => (m - overallMean) * (m - overallMean)) / (risks - 1);

        double averageObservations = (double)totalObservations / risks;
        double varianceOfHypotheticalMeans = betweenSum - expectedProcessVariance / averageObservations;

        return (expectedProcessVariance, varianceOfHypotheticalMeans);
    }

    /// <summary>Blends an individual estimate with a collective one.</summary>
    public static double Blend(double credibility, double ownExperience, double bookRate)
    {
        if (credibility is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(credibility), credibility,
                "a credibility weight lies in [0, 1]");
        }
        return credibility * ownExperience + (1 - credibility) * bookRate;
    }
}
