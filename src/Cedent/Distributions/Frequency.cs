using Cedent.Numerics;

namespace Cedent.Distributions;

/// <summary>
/// Poisson claim counts: independent arrivals at a constant rate.
/// </summary>
/// <remarks>
/// The default assumption everywhere in insurance, and it has one property that is both its
/// great convenience and its great weakness: mean and variance are equal. Real portfolios are
/// nearly always over-dispersed, because exposure is heterogeneous and hail does not arrive
/// independently, so a Poisson model understates the spread of the annual result. It is still
/// the right starting point, and <see cref="NegativeBinomial"/> is where to go when the data
/// says the ratio is not one.
/// </remarks>
public sealed class Poisson : IFrequencyDistribution
{
    public double Lambda { get; }

    public Poisson(double lambda)
    {
        if (lambda < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lambda), lambda, "a rate cannot be negative");
        }
        Lambda = lambda;
    }

    public string Name => $"Poisson(lambda={Lambda:G6})";

    public double Mean => Lambda;

    public double Variance => Lambda;

    public double Probability(int count)
    {
        if (count < 0)
        {
            return 0;
        }
        // In logs throughout: at a rate of a few hundred, both the power and the factorial
        // overflow long before their ratio does.
        return Math.Exp(-Lambda + count * Math.Log(Lambda == 0 ? 1 : Lambda)
                        - SpecialFunctions.LogGamma(count + 1));
    }

    public double Cdf(int count)
    {
        if (count < 0)
        {
            return 0;
        }
        // The identity P(N <= k) = Q(k+1, lambda). Summing the mass instead is O(k) and loses
        // accuracy well before a rate of a thousand.
        return SpecialFunctions.RegularizedGammaUpper(count + 1, Lambda);
    }

    public int Sample(RandomSource random)
    {
        if (Lambda <= 0)
        {
            return 0;
        }
        if (Lambda < 30)
        {
            // Knuth's product method: multiply uniforms until the product falls below e^-lambda.
            double limit = Math.Exp(-Lambda);
            double product = random.NextDouble();
            int count = 0;

            while (product > limit)
            {
                count++;
                product *= random.NextDouble();
            }
            return count;
        }

        // Above about thirty the product method takes lambda iterations on average, so this
        // switches to Atkinson's rejection method, whose cost does not grow with the rate.
        return SampleLarge(random);
    }

    private int SampleLarge(RandomSource random)
    {
        double c = 0.767 - 3.36 / Lambda;
        double beta = Math.PI / Math.Sqrt(3 * Lambda);
        double alpha = beta * Lambda;
        double k = Math.Log(c) - Lambda - Math.Log(beta);

        while (true)
        {
            double u = random.NextOpenDouble();
            double x = (alpha - Math.Log((1 - u) / u)) / beta;
            int n = (int)Math.Floor(x + 0.5);

            if (n < 0)
            {
                continue;
            }

            double v = random.NextOpenDouble();
            double y = alpha - beta * x;
            double temp = 1 + Math.Exp(y);
            double lhs = y + Math.Log(v / (temp * temp));
            double rhs = k + n * Math.Log(Lambda) - SpecialFunctions.LogGamma(n + 1);

            if (lhs <= rhs)
            {
                return n;
            }
        }
    }

    // p(k) = (lambda / k) p(k-1), so a = 0 and b = lambda.
    public double PanjerA => 0;

    public double PanjerB => Lambda;
}

/// <summary>
/// Negative binomial claim counts: a Poisson whose rate is itself uncertain.
/// </summary>
/// <remarks>
/// <para>
/// Parameterised here by the number of successes <c>r</c> and the odds <c>beta</c>, so that the
/// mean is <c>r * beta</c> and the variance is <c>r * beta * (1 + beta)</c>. The variance is
/// always larger than the mean, by exactly the factor <c>1 + beta</c>, which is what makes this
/// the standard answer to an over-dispersed portfolio.
/// </para>
/// <para>
/// The mixture reading is the useful one: a negative binomial is what a Poisson becomes when
/// its rate is drawn from a gamma. That is not a mathematical curiosity, it is a description of
/// a real book -- the rate genuinely is uncertain, because next year's weather and next year's
/// courts are not this year's.
/// </para>
/// </remarks>
public sealed class NegativeBinomial : IFrequencyDistribution
{
    /// <summary>The shape, which need not be an integer.</summary>
    public double R { get; }

    /// <summary>The odds parameter. Zero would be a Poisson.</summary>
    public double Beta { get; }

    public NegativeBinomial(double r, double beta)
    {
        if (r <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(r), r, "r must be positive");
        }
        if (beta <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(beta), beta, "beta must be positive");
        }
        R = r;
        Beta = beta;
    }

    /// <summary>
    /// Builds from a mean and a dispersion ratio -- variance over mean -- which is how the
    /// over-dispersion is actually measured on a portfolio.
    /// </summary>
    public static NegativeBinomial FromMeanAndDispersion(double mean, double dispersionRatio)
    {
        if (dispersionRatio <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(dispersionRatio), dispersionRatio,
                "a negative binomial is always over-dispersed; use a Poisson for a ratio of one "
                + "and a binomial below it");
        }
        double beta = dispersionRatio - 1;
        return new NegativeBinomial(mean / beta, beta);
    }

    public string Name => $"NegativeBinomial(r={R:G6}, beta={Beta:G6})";

    public double Mean => R * Beta;

    public double Variance => R * Beta * (1 + Beta);

    public double Probability(int count)
    {
        if (count < 0)
        {
            return 0;
        }
        double p = 1 / (1 + Beta);
        return Math.Exp(SpecialFunctions.LogGamma(R + count) - SpecialFunctions.LogGamma(R)
                        - SpecialFunctions.LogGamma(count + 1)
                        + R * Math.Log(p) + count * Math.Log(1 - p));
    }

    public double Cdf(int count)
    {
        if (count < 0)
        {
            return 0;
        }
        // Through the incomplete beta rather than by summing. At a mean of several hundred the
        // sum is both slow and progressively less accurate.
        return SpecialFunctions.RegularizedIncompleteBeta(R, count + 1, 1 / (1 + Beta));
    }

    /// <remarks>
    /// Sampled as the mixture it is: draw the rate from a gamma, then draw a Poisson with it.
    /// That is faster than inverting the CDF and it is also the model's own story, so a reader
    /// who understands the sampling understands the distribution.
    /// </remarks>
    public int Sample(RandomSource random)
    {
        double rate = random.NextGamma(R, 1 / Beta);
        return new Poisson(rate).Sample(random);
    }

    public double PanjerA => Beta / (1 + Beta);

    public double PanjerB => (R - 1) * Beta / (1 + Beta);
}

/// <summary>
/// Binomial claim counts: a fixed number of exposures, each of which either claims or does not.
/// </summary>
/// <remarks>
/// Under-dispersed -- variance below mean -- which is unusual in insurance and exactly right
/// for a closed group where nobody can claim twice. Credit life on a fixed set of loans, or a
/// warranty book with one claim per item.
/// </remarks>
public sealed class Binomial : IFrequencyDistribution
{
    public int Trials { get; }

    public double Probability_ { get; }

    public Binomial(int trials, double probability)
    {
        if (trials < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(trials), trials, "cannot be negative");
        }
        if (probability < 0 || probability > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(probability), probability, "must be in [0, 1]");
        }
        Trials = trials;
        Probability_ = probability;
    }

    public string Name => $"Binomial(n={Trials}, p={Probability_:F4})";

    public double Mean => Trials * Probability_;

    public double Variance => Trials * Probability_ * (1 - Probability_);

    public double Probability(int count)
    {
        if (count < 0 || count > Trials)
        {
            return 0;
        }
        if (Probability_ == 0)
        {
            return count == 0 ? 1 : 0;
        }
        if (Probability_ == 1)
        {
            return count == Trials ? 1 : 0;
        }
        return Math.Exp(SpecialFunctions.LogBinomial(Trials, count)
                        + count * Math.Log(Probability_)
                        + (Trials - count) * Math.Log(1 - Probability_));
    }

    public double Cdf(int count)
    {
        if (count < 0)
        {
            return 0;
        }
        if (count >= Trials)
        {
            return 1;
        }
        return SpecialFunctions.RegularizedIncompleteBeta(Trials - count, count + 1, 1 - Probability_);
    }

    public int Sample(RandomSource random)
    {
        int successes = 0;
        for (int i = 0; i < Trials; i++)
        {
            if (random.NextDouble() < Probability_)
            {
                successes++;
            }
        }
        return successes;
    }

    public double PanjerA => -Probability_ / (1 - Probability_);

    public double PanjerB => (Trials + 1) * Probability_ / (1 - Probability_);
}

/// <summary>
/// A fixed number of claims, every period.
/// </summary>
/// <remarks>
/// Not a model of anything, and useful for two things: isolating the severity side of a
/// simulation so that only one source of randomness is in play, and representing a known
/// schedule of losses.
/// </remarks>
public sealed class FixedCount : IFrequencyDistribution
{
    public int Count { get; }

    public FixedCount(int count)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "cannot be negative");
        }
        Count = count;
    }

    public string Name => $"Fixed({Count})";

    public double Mean => Count;

    public double Variance => 0;

    public double Probability(int count) => count == Count ? 1 : 0;

    public double Cdf(int count) => count >= Count ? 1 : 0;

    public int Sample(RandomSource random) => Count;

    // Not in the (a, b, 0) class -- there is no recurrence that produces a point mass -- so
    // Panjer cannot be used with it, and the recursion checks for exactly this.
    public double PanjerA => double.NaN;

    public double PanjerB => double.NaN;
}
