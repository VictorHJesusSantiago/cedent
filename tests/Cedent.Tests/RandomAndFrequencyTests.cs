using Cedent.Distributions;
using Cedent.Numerics;
using Xunit;

namespace Cedent.Tests;

/// <summary>
/// The generator and the counting distributions, which between them decide how many claims a
/// simulated year contains.
/// </summary>
public class RandomAndFrequencyTests
{
    [Fact]
    public void TheSameSeedGivesTheSameNumbers()
    {
        // The requirement is not "random enough". It is that a capital figure signed off today
        // can be reproduced from the seed alone in three years, by somebody else, on a
        // different machine and a different runtime.
        var first = new RandomSource(12345);
        var second = new RandomSource(12345);

        for (int i = 0; i < 1000; i++)
        {
            Assert.Equal(first.NextUInt64(), second.NextUInt64());
        }
    }

    [Fact]
    public void DifferentSeedsDivergeImmediately()
    {
        // Seeding xoshiro directly from a small integer leaves it correlated for thousands of
        // outputs, which in a simulation shows up as the early paths resembling one another.
        // The SplitMix expansion is what prevents it, and this is the test of that.
        var first = new RandomSource(1);
        var second = new RandomSource(2);

        int agreements = 0;
        for (int i = 0; i < 100; i++)
        {
            if (Math.Abs(first.NextDouble() - second.NextDouble()) < 0.01)
            {
                agreements++;
            }
        }
        Assert.True(agreements < 15,
            $"two seeds one apart produced {agreements} near-identical draws in the first hundred");
    }

    [Fact]
    public void UniformDrawsHaveTheRightMomentsAndStayInRange()
    {
        var random = new RandomSource(7);
        const int draws = 2_000_000;

        double sum = 0;
        double sumOfSquares = 0;
        for (int i = 0; i < draws; i++)
        {
            double u = random.NextDouble();
            Assert.True(u >= 0 && u < 1, $"a uniform draw came back as {u}");
            sum += u;
            sumOfSquares += u * u;
        }

        double mean = sum / draws;
        double variance = sumOfSquares / draws - mean * mean;

        Assert.Equal(0.5, mean, 3);
        Assert.Equal(1.0 / 12, variance, 3);
    }

    [Fact]
    public void TheOpenUniformNeverReturnsZero()
    {
        // A zero fed to a logarithm becomes an infinite claim. It happens about once every nine
        // quadrillion draws, which sounds impossible until an overnight portfolio run comes back
        // with one path at infinity and the mean of the whole book unusable.
        var random = new RandomSource(99);
        for (int i = 0; i < 1_000_000; i++)
        {
            Assert.True(random.NextOpenDouble() > 0);
        }
    }

    [Fact]
    public void GaussianDrawsHaveTheRightMomentsAndTails()
    {
        var random = new RandomSource(4242);
        const int draws = 1_000_000;

        double sum = 0;
        double sumOfSquares = 0;
        int beyondTwoSigma = 0;

        for (int i = 0; i < draws; i++)
        {
            double z = random.NextGaussian();
            sum += z;
            sumOfSquares += z * z;
            if (Math.Abs(z) > 2)
            {
                beyondTwoSigma++;
            }
        }

        double mean = sum / draws;
        Assert.True(Math.Abs(mean) < 0.005, $"mean was {mean}");
        Assert.Equal(1.0, sumOfSquares / draws - mean * mean, 2);

        // The shape as well as the moments: 4.55% of a normal lies beyond two standard
        // deviations, and a sampler with the right mean and variance can still have the wrong
        // tail.
        double proportion = (double)beyondTwoSigma / draws;
        Assert.True(Math.Abs(proportion - 0.0455) < 0.002, $"beyond two sigma: {proportion:P3}");
    }

    [Fact]
    public void GammaDrawsHaveTheRightMomentsForEveryShape()
    {
        // Shapes below one take a different code path -- the acceptance region degenerates and
        // the sampler boosts the shape and scales back down -- so both sides of one are needed.
        var random = new RandomSource(88);
        const int draws = 500_000;

        foreach ((double shape, double rate) in new[]
                 {
                     (0.3, 1.0), (0.9, 2.0), (1.0, 1.0), (2.5, 0.5), (40.0, 4.0),
                 })
        {
            double sum = 0;
            double sumOfSquares = 0;

            for (int i = 0; i < draws; i++)
            {
                double x = random.NextGamma(shape, rate);
                sum += x;
                sumOfSquares += x * x;
            }

            double mean = sum / draws;
            double variance = sumOfSquares / draws - mean * mean;
            double expectedMean = shape / rate;
            double expectedVariance = shape / (rate * rate);

            Assert.True(Math.Abs(mean - expectedMean) < 0.02 * expectedMean,
                $"gamma({shape}, {rate}): mean {mean:F4} against {expectedMean:F4}");
            Assert.True(Math.Abs(variance - expectedVariance) < 0.05 * expectedVariance,
                $"gamma({shape}, {rate}): variance {variance:F4} against {expectedVariance:F4}");
        }
    }

    [Fact]
    public void SplitStreamsAreIndependentAndReproducible()
    {
        // A run split across eight workers has to give the same answer as one split across one.
        // Sharing a generator behind a lock is reproducible only for a fixed thread count,
        // which is not reproducible.
        var parent = new RandomSource(1000);
        var streamThree = parent.Split(3);
        var alsoStreamThree = new RandomSource(1000).Split(3);
        var streamFour = parent.Split(4);

        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(streamThree.NextUInt64(), alsoStreamThree.NextUInt64());
        }

        var fresh = new RandomSource(1000).Split(3);
        int matches = 0;
        for (int i = 0; i < 100; i++)
        {
            if (fresh.NextUInt64() == streamFour.NextUInt64())
            {
                matches++;
            }
        }
        Assert.Equal(0, matches);
    }

    // ------------------------------------------------------------------ frequency

    private static IFrequencyDistribution[] Frequencies =>
    [
        new Poisson(0.5),
        new Poisson(4.2),
        new Poisson(75),
        new NegativeBinomial(3, 2),
        NegativeBinomial.FromMeanAndDispersion(20, 1.8),
        new Binomial(50, 0.08),
    ];

    [Fact]
    public void ProbabilityMassSumsToOne()
    {
        foreach (IFrequencyDistribution frequency in Frequencies)
        {
            double total = 0;
            for (int k = 0; k <= 5000; k++)
            {
                total += frequency.Probability(k);
            }
            Assert.True(Math.Abs(total - 1) < 1e-9, $"{frequency.Name} summed to {total}");
        }
    }

    [Fact]
    public void CdfAgreesWithTheCumulativeMass()
    {
        // The CDFs go through the incomplete gamma and incomplete beta rather than summing, so
        // this checks two independent routes to the same number.
        foreach (IFrequencyDistribution frequency in Frequencies)
        {
            double running = 0;
            for (int k = 0; k <= 200; k++)
            {
                running += frequency.Probability(k);
                Assert.True(Math.Abs(running - frequency.Cdf(k)) < 1e-9,
                    $"{frequency.Name} at k = {k}: summed {running}, CDF says {frequency.Cdf(k)}");
            }
        }
    }

    [Fact]
    public void PanjerParametersReproduceTheProbabilityRecurrence()
    {
        // The whole (a, b, 0) class is defined by p(k) = (a + b/k) p(k-1), and Panjer's
        // recursion for the aggregate distribution is built directly on it. If a or b were
        // wrong here, the exact aggregate answer would be wrong -- and it is the thing the
        // Monte Carlo engine is checked against, so the error would look like the simulation
        // being right.
        foreach (IFrequencyDistribution frequency in Frequencies)
        {
            Assert.True(frequency.SupportsPanjer(), $"{frequency.Name} should be in the class");

            for (int k = 1; k <= 60; k++)
            {
                double previous = frequency.Probability(k - 1);
                if (previous < 1e-250)
                {
                    continue;
                }
                double recurrence = (frequency.PanjerA + frequency.PanjerB / k) * previous;
                double direct = frequency.Probability(k);

                Assert.True(Math.Abs(recurrence - direct) < 1e-10 * Math.Max(1e-12, direct),
                    $"{frequency.Name} at k = {k}: recurrence {recurrence:E10}, direct {direct:E10}");
            }
        }
    }

    [Fact]
    public void FixedCountsAreNotInThePanjerClass()
    {
        // A point mass has no such recurrence, and the recursion has to refuse it rather than
        // silently producing an aggregate distribution that is not the right one.
        var fixedCount = new FixedCount(7);

        Assert.False(fixedCount.SupportsPanjer());
        Assert.Equal(7, fixedCount.Sample(new RandomSource(1)));
        Assert.Equal(0, fixedCount.Variance);
    }

    [Fact]
    public void SampledCountsHaveTheRightMomentsAndDispersion()
    {
        var random = new RandomSource(31337);
        const int draws = 400_000;

        foreach (IFrequencyDistribution frequency in Frequencies)
        {
            double sum = 0;
            double sumOfSquares = 0;

            for (int i = 0; i < draws; i++)
            {
                int n = frequency.Sample(random);
                Assert.True(n >= 0, "a claim count cannot be negative");
                sum += n;
                sumOfSquares += (double)n * n;
            }

            double mean = sum / draws;
            double variance = sumOfSquares / draws - mean * mean;

            Assert.True(Math.Abs(mean - frequency.Mean) < 0.02 * Math.Max(0.5, frequency.Mean),
                $"{frequency.Name}: sampled mean {mean:F4} against {frequency.Mean:F4}");
            Assert.True(Math.Abs(variance - frequency.Variance) < 0.06 * Math.Max(0.5, frequency.Variance),
                $"{frequency.Name}: sampled variance {variance:F4} against {frequency.Variance:F4}");
        }
    }

    [Fact]
    public void PoissonSwitchesSamplingMethodWithoutChangingTheDistribution()
    {
        // Below a rate of thirty the sampler multiplies uniforms; above it, it switches to
        // rejection, because the first method takes lambda iterations on average. Both have to
        // produce the same distribution, and the boundary is where a mistake would hide.
        var random = new RandomSource(555);

        foreach (double lambda in new[] { 29.0, 30.0, 31.0 })
        {
            var poisson = new Poisson(lambda);
            int[] counts = new int[200];
            const int draws = 300_000;

            for (int i = 0; i < draws; i++)
            {
                int n = poisson.Sample(random);
                if (n < counts.Length)
                {
                    counts[n]++;
                }
            }

            // Compare the empirical mass against the exact mass around the mode, where most of
            // the probability is and the sample is large enough to be decisive.
            for (int k = (int)lambda - 8; k <= (int)lambda + 8; k++)
            {
                double empirical = (double)counts[k] / draws;
                double exact = poisson.Probability(k);
                Assert.True(Math.Abs(empirical - exact) < 0.004,
                    $"lambda {lambda}, k = {k}: sampled {empirical:F5}, exact {exact:F5}");
            }
        }
    }

    [Fact]
    public void NegativeBinomialIsAlwaysOverDispersed()
    {
        var negativeBinomial = NegativeBinomial.FromMeanAndDispersion(30, 2.5);

        Assert.Equal(30, negativeBinomial.Mean, 9);
        Assert.Equal(2.5, negativeBinomial.DispersionRatio(), 9);
        Assert.True(negativeBinomial.Variance > negativeBinomial.Mean);

        // Below a ratio of one it is not a negative binomial at all, and saying so is better
        // than fitting a beta that will come out negative.
        Assert.Throws<ArgumentOutOfRangeException>(
            () => NegativeBinomial.FromMeanAndDispersion(30, 0.8));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => NegativeBinomial.FromMeanAndDispersion(30, 1.0));
    }

    [Fact]
    public void PoissonAndBinomialSitOnEitherSideOfTheDispersionLine()
    {
        Assert.Equal(1.0, new Poisson(12).DispersionRatio(), 12);
        Assert.True(new Binomial(50, 0.08).DispersionRatio() < 1,
            "a fixed set of exposures that can each claim once is under-dispersed");
        Assert.True(new NegativeBinomial(3, 2).DispersionRatio() > 1);
    }
}
