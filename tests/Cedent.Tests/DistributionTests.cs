using Cedent.Distributions;
using Cedent.Numerics;
using Xunit;

namespace Cedent.Tests;

/// <summary>
/// Every distribution, checked against something that is not itself.
/// </summary>
/// <remarks>
/// <para>
/// The central test here is <see cref="LimitedExpectedValueMatchesTheIntegralOfSurvival"/>,
/// and it is worth explaining why. There is an identity that holds for any non-negative random
/// variable: <c>E[min(X, d)]</c> is the area under the survival curve up to <c>d</c>. So every
/// closed-form limited expected value in this library -- five different formulas, each with its
/// own incomplete gamma or normal CDF and its own opportunity for a transcription error -- can
/// be checked by numerically integrating that distribution's own survival function.
/// </para>
/// <para>
/// It matters because those formulas are what price reinsurance. A layer is a difference of two
/// of them, and an error in one would produce a plausible number for every layer on the
/// programme, in the right order of magnitude, and wrong.
/// </para>
/// </remarks>
public class DistributionTests
{
    private static ISeverityDistribution[] Severities =>
    [
        new Exponential(50_000),
        Lognormal.FromMoments(45_000, 120_000),
        Lognormal.FromLogParameters(9.0, 1.5),
        new Pareto(2.5, 100_000),
        new Pareto(1.6, 250_000),
        GammaSeverity.FromMoments(30_000, 45_000),
        new GammaSeverity(0.7, 1.0 / 20_000),
        new Weibull(0.8, 40_000),
        new Weibull(2.0, 60_000),
    ];

    [Fact]
    public void LimitedExpectedValueMatchesTheIntegralOfSurvival()
    {
        // E[min(X, d)] is the area under S(x) from zero to d, for any non-negative X. Five
        // different closed forms, one identity to check them all against.
        foreach (ISeverityDistribution severity in Severities)
        {
            foreach (double limit in new[] { 1_000.0, 25_000.0, 100_000.0, 1_000_000.0 })
            {
                double closedForm = severity.LimitedExpectedValue(limit);
                double integrated = IntegrateSurvival(severity, limit);

                Assert.True(Math.Abs(closedForm - integrated) < 1e-6 * Math.Max(1, integrated),
                    $"{severity.Name}: the closed form gives E[X ^ {limit:N0}] = {closedForm:N4} "
                    + $"but integrating its own survival function gives {integrated:N4}");
            }
        }
    }

    /// <summary>Simpson's rule on the survival function, with enough panels to be the referee.</summary>
    private static double IntegrateSurvival(ISeverityDistribution severity, double limit)
    {
        const int panels = 200_000;
        double step = limit / panels;
        double total = severity.Survival(0) + severity.Survival(limit);

        for (int i = 1; i < panels; i++)
        {
            total += (i % 2 == 0 ? 2 : 4) * severity.Survival(i * step);
        }
        return total * step / 3;
    }

    [Fact]
    public void LimitedExpectedValueApproachesTheMean()
    {
        // As the limit goes to infinity the limited mean becomes the mean. For the Pareto with
        // alpha below one there is no mean, and the limited value grows without bound -- which
        // is exactly why a reinsurer can quote a layer on a risk whose unlimited cost does not
        // exist.
        foreach (ISeverityDistribution severity in Severities)
        {
            if (double.IsInfinity(severity.Mean))
            {
                continue;
            }
            double atVeryHighLimit = severity.LimitedExpectedValue(1e13);
            Assert.True(Math.Abs(atVeryHighLimit - severity.Mean) < 1e-4 * severity.Mean,
                $"{severity.Name}: mean {severity.Mean:N2}, limited mean {atVeryHighLimit:N2}");
        }
    }

    [Fact]
    public void LimitedExpectedValueIsZeroAtZeroAndRisesWithTheLimit()
    {
        foreach (ISeverityDistribution severity in Severities)
        {
            Assert.Equal(0, severity.LimitedExpectedValue(0));
            Assert.Equal(0, severity.LimitedExpectedValue(-100));

            double previous = 0;
            foreach (double limit in new[] { 1_000.0, 10_000.0, 100_000.0, 1_000_000.0 })
            {
                double current = severity.LimitedExpectedValue(limit);
                Assert.True(current > previous, $"{severity.Name} did not increase at {limit}");
                Assert.True(current <= limit + 1e-9,
                    $"{severity.Name}: E[X ^ {limit}] = {current} cannot exceed the limit itself");
                previous = current;
            }
        }
    }

    [Fact]
    public void ExponentialLayerCostMatchesItsClosedForm()
    {
        // A second, independent formula for the same thing. For the exponential, the cost of a
        // layer of width l above d is theta * (exp(-d/theta) - exp(-(d+l)/theta)) -- derived
        // from the memorylessness rather than from the limited expected value, so the two
        // routes agreeing is a real check and not a restatement.
        var severity = new Exponential(50_000);

        foreach ((double attachment, double limit) in new[]
                 {
                     (0.0, 25_000.0), (25_000.0, 25_000.0), (100_000.0, 400_000.0),
                     (250_000.0, 250_000.0),
                 })
        {
            double expected = 50_000
                * (Math.Exp(-attachment / 50_000) - Math.Exp(-(attachment + limit) / 50_000));

            Assert.Equal(expected, severity.LayerExpectedValue(attachment, limit), 8);
        }
    }

    [Fact]
    public void ParetoLayerCostIsFiniteEvenWithAnInfiniteMean()
    {
        // alpha = 0.9, so E[X] does not exist. The layer still does, and it is what a reinsurer
        // actually quotes. A model that threw here would be refusing to price the very risks
        // reinsurance exists for.
        var severity = new Pareto(0.9, 500_000);

        Assert.Equal(double.PositiveInfinity, severity.Mean);
        Assert.Equal(double.PositiveInfinity, severity.Variance);

        double layer = severity.LayerExpectedValue(1_000_000, 4_000_000);
        Assert.True(double.IsFinite(layer) && layer > 0,
            $"the layer cost came back as {layer}");
        Assert.True(layer < 4_000_000, "a layer cannot cost more than its own width");
    }

    [Fact]
    public void ParetoWithAlphaOneUsesTheLogarithmicBranch()
    {
        // alpha exactly one is a genuine singularity in the general formula, where the
        // expression divides by alpha - 1. The limit exists and is a logarithm; a formula that
        // did not special-case it would return infinity or NaN.
        var severity = new Pareto(1.0, 100_000);
        double limited = severity.LimitedExpectedValue(1_000_000);

        Assert.True(double.IsFinite(limited));
        Assert.Equal(100_000 * Math.Log(11), limited, 6);

        // And it is the limit of the neighbouring alphas, which is the real check.
        double justBelow = new Pareto(0.9999, 100_000).LimitedExpectedValue(1_000_000);
        double justAbove = new Pareto(1.0001, 100_000).LimitedExpectedValue(1_000_000);
        Assert.True(Math.Abs(justBelow - limited) < 500, $"{justBelow:N2} against {limited:N2}");
        Assert.True(Math.Abs(justAbove - limited) < 500, $"{justAbove:N2} against {limited:N2}");
    }

    [Fact]
    public void QuantilesInvertTheCdf()
    {
        foreach (ISeverityDistribution severity in Severities)
        {
            foreach (double p in new[] { 0.01, 0.1, 0.5, 0.9, 0.99, 0.995, 0.999 })
            {
                double x = severity.Quantile(p);
                double recovered = severity.Cdf(x);
                Assert.True(Math.Abs(recovered - p) < 1e-7,
                    $"{severity.Name}: quantile({p}) = {x:N4}, whose CDF is {recovered}");
            }
        }
    }

    [Fact]
    public void SurvivalIsTheComplementOfTheCdfWhereBothAreAccurate()
    {
        foreach (ISeverityDistribution severity in Severities)
        {
            foreach (double x in new[] { 100.0, 10_000.0, 250_000.0 })
            {
                Assert.Equal(1 - severity.Cdf(x), severity.Survival(x), 10);
            }
        }
    }

    [Fact]
    public void SampledMomentsMatchTheTheoreticalOnes()
    {
        // The distributions and the generator, tested together: a sampler that ignored a
        // parameter would still pass a CDF test and fail here.
        var random = new RandomSource(20240117);
        const int draws = 400_000;

        foreach (ISeverityDistribution severity in Severities)
        {
            if (double.IsInfinity(severity.Variance))
            {
                continue;   // a sample mean of an infinite-variance law converges too slowly to assert on
            }

            double sum = 0;
            for (int i = 0; i < draws; i++)
            {
                sum += severity.Sample(random);
            }
            double sampleMean = sum / draws;

            // Three standard errors of the sample mean, which a correct sampler exceeds about
            // once in three hundred runs -- and the seed is fixed, so it either passes or it
            // does not.
            double tolerance = 3 * severity.StandardDeviation() / Math.Sqrt(draws);
            Assert.True(Math.Abs(sampleMean - severity.Mean) < tolerance,
                $"{severity.Name}: sampled {sampleMean:N2}, expected {severity.Mean:N2} "
                + $"(tolerance {tolerance:N2})");
        }
    }

    [Fact]
    public void LognormalConvertsBetweenMomentsAndLogParameters()
    {
        // The parameters people quote are the mean and standard deviation of the claim; the
        // parameters the formula needs are of its logarithm. Passing one where the other was
        // expected produces a distribution with a mean around e^45000 and nothing complains.
        var severity = Lognormal.FromMoments(45_000, 120_000);

        Assert.Equal(45_000, severity.Mean, 6);
        Assert.Equal(120_000, severity.StandardDeviation(), 6);
        Assert.Equal(120_000.0 / 45_000, severity.CoefficientOfVariation(), 10);
    }

    [Fact]
    public void EmpiricalSeverityHasNothingToSayAboveItsLargestLoss()
    {
        // Not a defect in the interpolation -- it is what the data says, and it means a layer
        // attaching above the largest observed loss comes out free. Anyone pricing one needs
        // to know that, which is why the largest observation is exposed.
        double[] losses = [12_000, 45_000, 8_000, 230_000, 67_000, 19_000, 91_000];
        var severity = new EmpiricalSeverity(losses);

        Assert.Equal(230_000, severity.LargestObservation);
        Assert.Equal(losses.Average(), severity.Mean, 6);

        double aboveTheData = severity.LayerExpectedValue(500_000, 500_000);
        Assert.Equal(0, aboveTheData, 9);
    }

    [Fact]
    public void EmpiricalLimitedExpectedValueIsTheTruncatedAverage()
    {
        double[] losses = [10.0, 20.0, 30.0, 40.0, 50.0];
        var severity = new EmpiricalSeverity(losses);

        Assert.Equal(30.0, severity.Mean, 10);
        Assert.Equal((10 + 20 + 25 + 25 + 25) / 5.0, severity.LimitedExpectedValue(25), 10);
    }

    [Fact]
    public void SeveritiesRejectImpossibleParameters()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Exponential(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Exponential(-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Pareto(-1, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Pareto(2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lognormal.FromMoments(-1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Weibull(1, -3));
        Assert.Throws<ArgumentException>(() => new EmpiricalSeverity([42.0]));
    }
}
