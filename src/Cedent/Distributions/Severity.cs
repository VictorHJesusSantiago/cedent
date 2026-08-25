using Cedent.Numerics;

namespace Cedent.Distributions;

/// <summary>
/// Exponential severity: constant hazard, no memory.
/// </summary>
/// <remarks>
/// Rarely a good model for claim size and constantly useful anyway, because everything about
/// it is in closed form. It is the distribution used here to check the layer arithmetic, the
/// Panjer recursion and the simulation against exact answers.
/// </remarks>
public sealed class Exponential : ISeverityDistribution
{
    /// <summary>The scale, which for this distribution is also the mean.</summary>
    public double Scale { get; }

    public Exponential(double mean)
    {
        if (mean <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mean), mean, "the mean must be positive");
        }
        Scale = mean;
    }

    public string Name => $"Exponential(mean={Scale:N0})";

    public double Mean => Scale;

    public double Variance => Scale * Scale;

    public double Density(double x) => x < 0 ? 0 : Math.Exp(-x / Scale) / Scale;

    public double Cdf(double x) => x <= 0 ? 0 : 1 - Math.Exp(-x / Scale);

    public double Survival(double x) => x <= 0 ? 1 : Math.Exp(-x / Scale);

    public double Quantile(double probability) => -Scale * Math.Log(1 - probability);

    public double Sample(RandomSource random) => Scale * random.NextExponential();

    public double LimitedExpectedValue(double limit)
        => limit <= 0 ? 0 : Scale * (1 - Math.Exp(-limit / Scale));
}

/// <summary>
/// Lognormal severity -- the workhorse of property and liability claim modelling.
/// </summary>
/// <remarks>
/// <para>
/// Its parameters are the mean and standard deviation of the <em>logarithm</em>, which is a
/// perennial source of confusion, so this class is constructed from the moments people
/// actually quote and converts. Passing a mean of 50,000 where sigma was expected produces a
/// distribution with a mean around <c>e^50000</c>, and nothing downstream will question it.
/// </para>
/// </remarks>
public sealed class Lognormal : ISeverityDistribution
{
    /// <summary>Mean of the underlying normal.</summary>
    public double Mu { get; }

    /// <summary>Standard deviation of the underlying normal.</summary>
    public double Sigma { get; }

    private Lognormal(double mu, double sigma)
    {
        if (sigma <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sigma), sigma, "sigma must be positive");
        }
        Mu = mu;
        Sigma = sigma;
    }

    /// <summary>Builds from the log-scale parameters directly.</summary>
    public static Lognormal FromLogParameters(double mu, double sigma) => new(mu, sigma);

    /// <summary>
    /// Builds from the mean and standard deviation of the claim size itself, which is how an
    /// actuary describes a book: "average claim 45,000, standard deviation 120,000".
    /// </summary>
    public static Lognormal FromMoments(double mean, double standardDeviation)
    {
        if (mean <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mean), mean, "the mean must be positive");
        }
        if (standardDeviation <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(standardDeviation), standardDeviation, "the standard deviation must be positive");
        }

        double coefficientOfVariation = standardDeviation / mean;
        double sigmaSquared = Math.Log(1 + coefficientOfVariation * coefficientOfVariation);
        return new Lognormal(Math.Log(mean) - sigmaSquared / 2, Math.Sqrt(sigmaSquared));
    }

    public string Name => $"Lognormal(mu={Mu:F4}, sigma={Sigma:F4})";

    public double Mean => Math.Exp(Mu + Sigma * Sigma / 2);

    public double Variance => (Math.Exp(Sigma * Sigma) - 1) * Math.Exp(2 * Mu + Sigma * Sigma);

    public double Density(double x)
    {
        if (x <= 0)
        {
            return 0;
        }
        double z = (Math.Log(x) - Mu) / Sigma;
        return SpecialFunctions.NormalPdf(z) / (x * Sigma);
    }

    public double Cdf(double x) => x <= 0 ? 0 : SpecialFunctions.NormalCdf((Math.Log(x) - Mu) / Sigma);

    public double Survival(double x)
        => x <= 0 ? 1 : 0.5 * SpecialFunctions.Erfc((Math.Log(x) - Mu) / (Sigma * Math.Sqrt(2)));

    public double Quantile(double probability)
        => Math.Exp(Mu + Sigma * SpecialFunctions.NormalQuantile(probability));

    public double Sample(RandomSource random) => Math.Exp(Mu + Sigma * random.NextGaussian());

    /// <remarks>
    /// The standard result: the part below the limit is the mean times a shifted normal CDF,
    /// and the part above is the limit times the probability of exceeding it.
    /// </remarks>
    public double LimitedExpectedValue(double limit)
    {
        if (limit <= 0)
        {
            return 0;
        }
        double z = (Math.Log(limit) - Mu) / Sigma;
        return Mean * SpecialFunctions.NormalCdf(z - Sigma) + limit * SpecialFunctions.NormalCdf(-z);
    }
}

/// <summary>
/// Pareto severity, in the two-parameter form used in reinsurance:
/// <c>S(x) = (theta / (theta + x))^alpha</c>.
/// </summary>
/// <remarks>
/// <para>
/// The distribution for large losses, and the one that punishes carelessness. Its mean is
/// finite only when <c>alpha &gt; 1</c> and its variance only when <c>alpha &gt; 2</c>, and
/// alphas between one and two are entirely realistic for liability and catastrophe layers.
/// A model with an infinite variance is not broken -- it is telling the truth about a market
/// where the largest loss on record is usually the most recent one.
/// </para>
/// <para>
/// So the moments here return infinity rather than throwing, and every consumer has to decide
/// what to do about it. A standard deviation that silently comes back as a large finite number
/// would be far worse.
/// </para>
/// </remarks>
public sealed class Pareto : ISeverityDistribution
{
    /// <summary>The tail index. Smaller means heavier.</summary>
    public double Alpha { get; }

    /// <summary>The scale.</summary>
    public double Theta { get; }

    public Pareto(double alpha, double theta)
    {
        if (alpha <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(alpha), alpha, "alpha must be positive");
        }
        if (theta <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(theta), theta, "theta must be positive");
        }
        Alpha = alpha;
        Theta = theta;
    }

    public string Name => $"Pareto(alpha={Alpha:F3}, theta={Theta:N0})";

    public double Mean => Alpha <= 1 ? double.PositiveInfinity : Theta / (Alpha - 1);

    public double Variance
    {
        get
        {
            if (Alpha <= 2)
            {
                return double.PositiveInfinity;
            }
            double mean = Mean;
            double secondMoment = 2 * Theta * Theta / ((Alpha - 1) * (Alpha - 2));
            return secondMoment - mean * mean;
        }
    }

    public double Density(double x)
        => x < 0 ? 0 : Alpha * Math.Pow(Theta, Alpha) / Math.Pow(Theta + x, Alpha + 1);

    public double Cdf(double x) => x <= 0 ? 0 : 1 - Math.Pow(Theta / (Theta + x), Alpha);

    public double Survival(double x) => x <= 0 ? 1 : Math.Pow(Theta / (Theta + x), Alpha);

    public double Quantile(double probability)
        => Theta * (Math.Pow(1 - probability, -1 / Alpha) - 1);

    public double Sample(RandomSource random)
        => Theta * (Math.Pow(random.NextOpenDouble(), -1 / Alpha) - 1);

    /// <remarks>
    /// Finite for every alpha, including the ones with an infinite mean -- which is the whole
    /// reason a reinsurer can quote a layer on a risk whose unlimited expected cost does not
    /// exist. The <c>alpha == 1</c> case is a genuine singularity in the general formula and
    /// resolves to a logarithm.
    /// </remarks>
    public double LimitedExpectedValue(double limit)
    {
        if (limit <= 0)
        {
            return 0;
        }
        if (Math.Abs(Alpha - 1) < 1e-12)
        {
            return Theta * Math.Log((Theta + limit) / Theta);
        }
        return Theta / (Alpha - 1) * (1 - Math.Pow(Theta / (Theta + limit), Alpha - 1));
    }
}

/// <summary>
/// Gamma severity: the sum of independent exponential waiting times, and a reasonable model
/// for claims that accumulate rather than arrive whole.
/// </summary>
public sealed class GammaSeverity : ISeverityDistribution
{
    public double Shape { get; }

    public double Rate { get; }

    public GammaSeverity(double shape, double rate)
    {
        if (shape <= 0 || rate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(shape), "shape and rate must be positive");
        }
        Shape = shape;
        Rate = rate;
    }

    public static GammaSeverity FromMoments(double mean, double standardDeviation)
    {
        double variance = standardDeviation * standardDeviation;
        return new GammaSeverity(mean * mean / variance, mean / variance);
    }

    public string Name => $"Gamma(shape={Shape:F3}, rate={Rate:G4})";

    public double Mean => Shape / Rate;

    public double Variance => Shape / (Rate * Rate);

    public double Density(double x)
    {
        if (x < 0)
        {
            return 0;
        }
        if (x == 0)
        {
            return Shape < 1 ? double.PositiveInfinity : Shape == 1 ? Rate : 0;
        }
        return Math.Exp(Shape * Math.Log(Rate) + (Shape - 1) * Math.Log(x) - Rate * x
                        - SpecialFunctions.LogGamma(Shape));
    }

    public double Cdf(double x)
        => x <= 0 ? 0 : SpecialFunctions.RegularizedGammaLower(Shape, Rate * x);

    public double Survival(double x)
        => x <= 0 ? 1 : SpecialFunctions.RegularizedGammaUpper(Shape, Rate * x);

    public double Quantile(double probability)
        => SpecialFunctions.GammaQuantile(Shape, Rate, probability);

    public double Sample(RandomSource random) => random.NextGamma(Shape, Rate);

    /// <remarks>
    /// The identity is that truncating a gamma at <c>d</c> raises its shape by one inside the
    /// incomplete gamma: <c>E[X ^ d] = (alpha/lambda) P(alpha+1, lambda d) + d Q(alpha, lambda d)</c>.
    /// </remarks>
    public double LimitedExpectedValue(double limit)
    {
        if (limit <= 0)
        {
            return 0;
        }
        double scaled = Rate * limit;
        return Mean * SpecialFunctions.RegularizedGammaLower(Shape + 1, scaled)
               + limit * SpecialFunctions.RegularizedGammaUpper(Shape, scaled);
    }
}

/// <summary>
/// Weibull severity, with survival <c>exp(-(x/theta)^tau)</c>.
/// </summary>
/// <remarks>
/// The shape decides the tail: below one the hazard falls and the tail is heavy, above one the
/// hazard rises and the tail is light. At exactly one it is the exponential.
/// </remarks>
public sealed class Weibull : ISeverityDistribution
{
    public double Shape { get; }

    public double Scale { get; }

    public Weibull(double shape, double scale)
    {
        if (shape <= 0 || scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(shape), "shape and scale must be positive");
        }
        Shape = shape;
        Scale = scale;
    }

    public string Name => $"Weibull(shape={Shape:F3}, scale={Scale:N0})";

    public double Mean => Scale * Math.Exp(SpecialFunctions.LogGamma(1 + 1 / Shape));

    public double Variance
    {
        get
        {
            double first = Math.Exp(SpecialFunctions.LogGamma(1 + 1 / Shape));
            double second = Math.Exp(SpecialFunctions.LogGamma(1 + 2 / Shape));
            return Scale * Scale * (second - first * first);
        }
    }

    public double Density(double x)
    {
        if (x < 0)
        {
            return 0;
        }
        double scaled = x / Scale;
        return Shape / Scale * Math.Pow(scaled, Shape - 1) * Math.Exp(-Math.Pow(scaled, Shape));
    }

    public double Cdf(double x) => x <= 0 ? 0 : 1 - Math.Exp(-Math.Pow(x / Scale, Shape));

    public double Survival(double x) => x <= 0 ? 1 : Math.Exp(-Math.Pow(x / Scale, Shape));

    public double Quantile(double probability)
        => Scale * Math.Pow(-Math.Log(1 - probability), 1 / Shape);

    public double Sample(RandomSource random)
        => Scale * Math.Pow(random.NextExponential(), 1 / Shape);

    public double LimitedExpectedValue(double limit)
    {
        if (limit <= 0)
        {
            return 0;
        }
        double transformed = Math.Pow(limit / Scale, Shape);
        return Mean * SpecialFunctions.RegularizedGammaLower(1 + 1 / Shape, transformed)
               + limit * Math.Exp(-transformed);
    }
}

/// <summary>
/// A severity read straight off a loss run, with linear interpolation between the observations.
/// </summary>
/// <remarks>
/// <para>
/// The honest choice when there is enough data and no reason to believe a parametric form. Its
/// weakness is exactly where it matters most: it has no tail beyond the largest loss observed,
/// so a layer attaching above that comes out costing precisely nothing. That is not a defect in
/// the interpolation, it is what the data says, and a reinsurance layer priced this way would
/// be free.
/// </para>
/// <para>
/// Hence <see cref="LargestObservation"/>, so a caller can check before pricing above it.
/// </para>
/// </remarks>
public sealed class EmpiricalSeverity : ISeverityDistribution
{
    private readonly double[] _sorted;

    public EmpiricalSeverity(IEnumerable<double> observations)
    {
        _sorted = observations.Where(x => x >= 0).OrderBy(x => x).ToArray();
        if (_sorted.Length < 2)
        {
            throw new ArgumentException("an empirical severity needs at least two observations",
                nameof(observations));
        }
    }

    public string Name => $"Empirical({_sorted.Length} claims)";

    public int Count => _sorted.Length;

    /// <summary>Above this, the distribution says nothing at all.</summary>
    public double LargestObservation => _sorted[^1];

    public double Mean => _sorted.Average();

    public double Variance
    {
        get
        {
            double mean = Mean;
            // The sample variance, with the Bessel correction: these are observations, not the
            // population, and for a loss run of thirty claims the difference is not academic.
            return _sorted.Sum(x => (x - mean) * (x - mean)) / (_sorted.Length - 1);
        }
    }

    public double Density(double x)
    {
        // A step of width equal to the gap to the next observation. Crude, and only ever used
        // for display; nothing in the pricing path calls it.
        int index = Array.BinarySearch(_sorted, x);
        if (index < 0)
        {
            index = ~index;
        }
        if (index <= 0 || index >= _sorted.Length)
        {
            return 0;
        }
        double width = _sorted[index] - _sorted[index - 1];
        return width <= 0 ? 0 : 1.0 / (_sorted.Length * width);
    }

    public double Cdf(double x)
    {
        int below = 0;
        while (below < _sorted.Length && _sorted[below] <= x)
        {
            below++;
        }
        return (double)below / _sorted.Length;
    }

    public double Survival(double x) => 1 - Cdf(x);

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

        // Linear interpolation between order statistics, the convention where the k-th of n
        // observations sits at probability (k - 0.5) / n. Placing it at k/n instead makes the
        // largest observation the maximum possible loss, which no loss run supports.
        double position = probability * _sorted.Length - 0.5;
        int lower = (int)Math.Floor(position);
        double fraction = position - lower;

        if (lower < 0)
        {
            return _sorted[0];
        }
        if (lower >= _sorted.Length - 1)
        {
            return _sorted[^1];
        }
        return _sorted[lower] + fraction * (_sorted[lower + 1] - _sorted[lower]);
    }

    public double Sample(RandomSource random) => Quantile(random.NextDouble());

    public double LimitedExpectedValue(double limit)
        => limit <= 0 ? 0 : _sorted.Average(x => Math.Min(x, limit));
}
