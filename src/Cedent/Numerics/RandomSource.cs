namespace Cedent.Numerics;

/// <summary>
/// The engine's source of randomness: xoshiro256** seeded through SplitMix64.
/// </summary>
/// <remarks>
/// <para>
/// Not <see cref="System.Random"/>, for one reason that matters and one that matters more.
/// The one that matters: <c>System.Random</c>'s algorithm is not contractually fixed, and a
/// capital number that changes when the runtime is upgraded is a capital number nobody can
/// sign off. The one that matters more: an actuarial result has to be reproducible on demand,
/// years later, by somebody else, from the seed alone. That is a regulatory expectation, not
/// a convenience.
/// </para>
/// <para>
/// xoshiro256** has a period of 2^256 - 1, passes the standard statistical batteries, and is
/// fast enough that a million-path simulation spends its time on the distributions rather than
/// on the generator.
/// </para>
/// </remarks>
public sealed class RandomSource
{
    private ulong _s0;
    private ulong _s1;
    private ulong _s2;
    private ulong _s3;

    private double _spareGaussian;
    private bool _hasSpareGaussian;

    /// <summary>The seed this source was created with, so a run can be reproduced exactly.</summary>
    public ulong Seed { get; }

    public RandomSource(ulong seed)
    {
        Seed = seed;

        // SplitMix64 to expand one seed into four state words. Seeding the state directly from
        // a small number leaves xoshiro correlated for its first few thousand outputs, which
        // in a simulation shows up as the early paths resembling one another.
        ulong z = seed;
        _s0 = SplitMix(ref z);
        _s1 = SplitMix(ref z);
        _s2 = SplitMix(ref z);
        _s3 = SplitMix(ref z);
    }

    private static ulong SplitMix(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    private static ulong RotateLeft(ulong x, int k) => (x << k) | (x >> (64 - k));

    /// <summary>The next raw 64-bit output.</summary>
    public ulong NextUInt64()
    {
        ulong result = RotateLeft(_s1 * 5, 7) * 9;
        ulong t = _s1 << 17;

        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = RotateLeft(_s3, 45);

        return result;
    }

    /// <summary>A uniform variate in <c>[0, 1)</c>.</summary>
    /// <remarks>
    /// The top 53 bits, which is exactly the mantissa of a double. Taking the low bits instead
    /// is a classic error: in many generators they are markedly less random than the high ones.
    /// </remarks>
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);

    /// <summary>
    /// A uniform variate in <c>(0, 1)</c>, with both endpoints excluded.
    /// </summary>
    /// <remarks>
    /// For inverse-transform sampling. A zero would be fed to a logarithm and come back as an
    /// infinite claim -- roughly once every nine quadrillion draws, which sounds impossible
    /// until a portfolio model runs overnight and one path returns infinity.
    /// </remarks>
    public double NextOpenDouble()
    {
        double u;
        do
        {
            u = NextDouble();
        }
        while (u <= 0);
        return u;
    }

    /// <summary>A uniform variate in <c>[lower, upper)</c>.</summary>
    public double NextDouble(double lower, double upper) => lower + (upper - lower) * NextDouble();

    /// <summary>A non-negative integer below <paramref name="exclusiveUpper"/>.</summary>
    public int NextInt(int exclusiveUpper)
    {
        if (exclusiveUpper <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(exclusiveUpper));
        }
        return (int)(NextDouble() * exclusiveUpper);
    }

    /// <summary>A standard normal variate, by the polar Box-Muller method.</summary>
    /// <remarks>
    /// The polar form generates two variates at a time and the spare is kept, so the amortised
    /// cost is one rejection loop and one square root per variate. Caching it makes the
    /// sequence depend on how many normals have been drawn -- which is fine, and is why a
    /// simulation that wants reproducibility must not share one source across threads.
    /// </remarks>
    public double NextGaussian()
    {
        if (_hasSpareGaussian)
        {
            _hasSpareGaussian = false;
            return _spareGaussian;
        }

        double u, v, s;
        do
        {
            u = 2 * NextDouble() - 1;
            v = 2 * NextDouble() - 1;
            s = u * u + v * v;
        }
        while (s >= 1 || s == 0);

        double factor = Math.Sqrt(-2 * Math.Log(s) / s);
        _spareGaussian = v * factor;
        _hasSpareGaussian = true;
        return u * factor;
    }

    /// <summary>A normal variate with the given mean and standard deviation.</summary>
    public double NextGaussian(double mean, double standardDeviation)
        => mean + standardDeviation * NextGaussian();

    /// <summary>A standard exponential variate.</summary>
    public double NextExponential() => -Math.Log(NextOpenDouble());

    /// <summary>
    /// A gamma variate, by Marsaglia and Tsang's method.
    /// </summary>
    /// <remarks>
    /// The building block for a great deal else: a negative binomial is a Poisson with a gamma
    /// mean, a beta is a ratio of gammas, and a chi-squared is a gamma with a half-integer
    /// shape. Shapes below one are handled by the standard boost, because the acceptance
    /// region degenerates there.
    /// </remarks>
    public double NextGamma(double shape, double rate)
    {
        if (shape <= 0 || rate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(shape), "shape and rate must be positive");
        }

        if (shape < 1)
        {
            // Boost the shape by one and scale back down. Sampling the sub-unit shape directly
            // has an acceptance probability that goes to zero as the shape does.
            double boosted = NextGamma(shape + 1, rate);
            return boosted * Math.Pow(NextOpenDouble(), 1.0 / shape);
        }

        double d = shape - 1.0 / 3.0;
        double c = 1.0 / Math.Sqrt(9 * d);

        while (true)
        {
            double x = NextGaussian();
            double v = 1 + c * x;
            if (v <= 0)
            {
                continue;
            }

            v = v * v * v;
            double u = NextOpenDouble();
            double xSquared = x * x;

            // The cheap squeeze first: it accepts the great majority of draws without a
            // logarithm.
            if (u < 1 - 0.0331 * xSquared * xSquared)
            {
                return d * v / rate;
            }
            if (Math.Log(u) < 0.5 * xSquared + d * (1 - v + Math.Log(v)))
            {
                return d * v / rate;
            }
        }
    }

    /// <summary>An independent source derived from this one, for a parallel worker.</summary>
    /// <remarks>
    /// Streams are separated by seed rather than by sharing state, so a run split across eight
    /// workers gives the same answer as one split across one. A shared generator behind a lock
    /// would be reproducible only for a fixed thread count, which is not reproducible at all.
    /// </remarks>
    public RandomSource Split(ulong stream) => new(Seed ^ SplitMix(ref stream));
}
