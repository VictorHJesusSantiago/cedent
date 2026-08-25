namespace Cedent.Numerics;

/// <summary>
/// The handful of special functions every distribution in this library is built on.
/// </summary>
/// <remarks>
/// <para>
/// Written out rather than taken from a library, because they are the foundation: a lognormal
/// quantile is an inverse normal CDF, a gamma CDF is a regularised incomplete gamma, a
/// negative binomial CDF is a regularised incomplete beta, and a Poisson CDF is an incomplete
/// gamma read backwards. Every number this engine produces passes through one of them, so
/// they are the first thing built and the first thing tested against published values.
/// </para>
/// <para>
/// Accuracy matters more here than anywhere else in the project, and not uniformly: it matters
/// most in the far tail. An actuary asks for the 99.5th percentile because that is where
/// solvency capital is set, and a quantile routine that is excellent in the body and sloppy
/// beyond three standard deviations is precisely useless. That is why the inverse normal below
/// carries a refinement step it would not need for ordinary work.
/// </para>
/// </remarks>
public static class SpecialFunctions
{
    private const double Epsilon = 1e-15;
    private const int MaximumIterations = 400;

    /// <summary>Natural log of the gamma function, by the Lanczos approximation.</summary>
    /// <remarks>
    /// The log rather than the function itself, because <c>Gamma(200)</c> overflows a double
    /// and factorials of that size turn up routinely in a Panjer recursion or a negative
    /// binomial with a large dispersion parameter.
    /// </remarks>
    public static double LogGamma(double x)
    {
        if (x <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "log-gamma needs a positive argument");
        }

        // Lanczos g = 7, n = 9. Accurate to about fifteen significant figures over the range
        // this library uses.
        double[] coefficients =
        [
            0.99999999999980993,
            676.5203681218851,
            -1259.1392167224028,
            771.32342877765313,
            -176.61502916214059,
            12.507343278686905,
            -0.13857109526572012,
            9.9843695780195716e-6,
            1.5056327351493116e-7,
        ];

        if (x < 0.5)
        {
            // Reflection: Gamma(x)Gamma(1-x) = pi / sin(pi x). The Lanczos series is only good
            // for x >= 0.5, and reflecting is cheaper and more accurate than extending it.
            return Math.Log(Math.PI / Math.Abs(Math.Sin(Math.PI * x))) - LogGamma(1 - x);
        }

        double z = x - 1;
        double series = coefficients[0];
        for (int i = 1; i < coefficients.Length; i++)
        {
            series += coefficients[i] / (z + i);
        }

        double t = z + 7.5;
        return 0.5 * Math.Log(2 * Math.PI) + (z + 0.5) * Math.Log(t) - t + Math.Log(series);
    }

    /// <summary>Natural log of the beta function.</summary>
    public static double LogBeta(double a, double b) => LogGamma(a) + LogGamma(b) - LogGamma(a + b);

    /// <summary>Natural log of the binomial coefficient, for large arguments.</summary>
    public static double LogBinomial(double n, double k)
        => LogGamma(n + 1) - LogGamma(k + 1) - LogGamma(n - k + 1);

    /// <summary>
    /// The regularised lower incomplete gamma function <c>P(a, x)</c>.
    /// </summary>
    /// <remarks>
    /// This is the gamma distribution's CDF, and by a standard identity it is also the Poisson
    /// survival function -- which is why one routine serves both the severity and the frequency
    /// side of the book.
    /// </remarks>
    public static double RegularizedGammaLower(double a, double x)
    {
        if (a <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(a), a, "shape must be positive");
        }
        if (x < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "argument must not be negative");
        }
        if (x == 0)
        {
            return 0;
        }

        // The series converges quickly below the mean and the continued fraction above it.
        // Using either one everywhere is where naive implementations lose their accuracy.
        return x < a + 1 ? GammaSeries(a, x) : 1 - GammaContinuedFraction(a, x);
    }

    /// <summary>The regularised upper incomplete gamma function <c>Q(a, x) = 1 - P(a, x)</c>.</summary>
    public static double RegularizedGammaUpper(double a, double x)
    {
        if (x == 0)
        {
            return 1;
        }
        return x < a + 1 ? 1 - GammaSeries(a, x) : GammaContinuedFraction(a, x);
    }

    private static double GammaSeries(double a, double x)
    {
        double term = 1.0 / a;
        double sum = term;

        for (int i = 1; i <= MaximumIterations; i++)
        {
            term *= x / (a + i);
            sum += term;
            if (Math.Abs(term) < Math.Abs(sum) * Epsilon)
            {
                break;
            }
        }
        return sum * Math.Exp(-x + a * Math.Log(x) - LogGamma(a));
    }

    private static double GammaContinuedFraction(double a, double x)
    {
        // Lentz's algorithm. The tiny floor keeps a zero denominator from becoming an infinity
        // that then propagates through everything downstream.
        const double tiny = 1e-300;

        double b = x + 1 - a;
        double c = 1 / tiny;
        double d = 1 / b;
        double h = d;

        for (int i = 1; i <= MaximumIterations; i++)
        {
            double an = -i * (i - a);
            b += 2;
            d = an * d + b;
            if (Math.Abs(d) < tiny)
            {
                d = tiny;
            }
            c = b + an / c;
            if (Math.Abs(c) < tiny)
            {
                c = tiny;
            }
            d = 1 / d;

            double delta = d * c;
            h *= delta;
            if (Math.Abs(delta - 1) < Epsilon)
            {
                break;
            }
        }
        return Math.Exp(-x + a * Math.Log(x) - LogGamma(a)) * h;
    }

    /// <summary>
    /// The regularised incomplete beta function <c>I_x(a, b)</c>.
    /// </summary>
    /// <remarks>
    /// The CDF of the beta distribution, and through it of the binomial and negative binomial.
    /// Summing a negative binomial's probability mass instead works until the mean is in the
    /// thousands, at which point it is both slow and inaccurate.
    /// </remarks>
    public static double RegularizedIncompleteBeta(double a, double b, double x)
    {
        if (x < 0 || x > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "must lie in [0, 1]");
        }
        if (x == 0)
        {
            return 0;
        }
        if (x == 1)
        {
            return 1;
        }

        double front = Math.Exp(a * Math.Log(x) + b * Math.Log(1 - x) - LogBeta(a, b));

        // The continued fraction converges only for x below the distribution's mode; the
        // symmetry I_x(a,b) = 1 - I_{1-x}(b,a) covers the rest.
        return x < (a + 1) / (a + b + 2)
            ? front * BetaContinuedFraction(a, b, x) / a
            : 1 - Math.Exp(b * Math.Log(1 - x) + a * Math.Log(x) - LogBeta(b, a))
                  * BetaContinuedFraction(b, a, 1 - x) / b;
    }

    private static double BetaContinuedFraction(double a, double b, double x)
    {
        const double tiny = 1e-300;

        double qab = a + b;
        double qap = a + 1;
        double qam = a - 1;

        double c = 1;
        double d = 1 - qab * x / qap;
        if (Math.Abs(d) < tiny)
        {
            d = tiny;
        }
        d = 1 / d;
        double h = d;

        for (int m = 1; m <= MaximumIterations; m++)
        {
            int m2 = 2 * m;

            double aa = m * (b - m) * x / ((qam + m2) * (a + m2));
            d = 1 + aa * d;
            if (Math.Abs(d) < tiny)
            {
                d = tiny;
            }
            c = 1 + aa / c;
            if (Math.Abs(c) < tiny)
            {
                c = tiny;
            }
            d = 1 / d;
            h *= d * c;

            aa = -(a + m) * (qab + m) * x / ((a + m2) * (qap + m2));
            d = 1 + aa * d;
            if (Math.Abs(d) < tiny)
            {
                d = tiny;
            }
            c = 1 + aa / c;
            if (Math.Abs(c) < tiny)
            {
                c = tiny;
            }
            d = 1 / d;

            double delta = d * c;
            h *= delta;

            if (Math.Abs(delta - 1) < Epsilon)
            {
                break;
            }
        }
        return h;
    }

    /// <summary>The error function.</summary>
    public static double Erf(double x)
        => x < 0 ? -RegularizedGammaLower(0.5, x * x) : RegularizedGammaLower(0.5, x * x);

    /// <summary>The complementary error function, <c>1 - erf(x)</c>.</summary>
    /// <remarks>
    /// Computed directly rather than as <c>1 - Erf(x)</c>. For large x the error function is
    /// within rounding of one, so the subtraction cancels every significant digit and returns
    /// zero -- exactly in the tail where the answer is wanted.
    /// </remarks>
    public static double Erfc(double x)
        => x < 0 ? 1 + RegularizedGammaLower(0.5, x * x) : RegularizedGammaUpper(0.5, x * x);

    /// <summary>The standard normal CDF.</summary>
    public static double NormalCdf(double x) => 0.5 * Erfc(-x / Math.Sqrt(2));

    /// <summary>The standard normal density.</summary>
    public static double NormalPdf(double x) => Math.Exp(-0.5 * x * x) / Math.Sqrt(2 * Math.PI);

    /// <summary>
    /// The standard normal quantile: the inverse of <see cref="NormalCdf"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Acklam's rational approximation, which is good to about one part in a billion, followed
    /// by a single step of Halley's method that takes it to full double precision.
    /// </para>
    /// <para>
    /// The refinement is not gold-plating. This function decides where the 99.5th percentile of
    /// a lognormal severity sits, which is where regulatory capital is set; an error of one
    /// part in a billion in the probability becomes a visible error in the money once it is
    /// pushed through an exponential. The extra step costs one CDF evaluation.
    /// </para>
    /// </remarks>
    public static double NormalQuantile(double p)
    {
        if (p <= 0 || p >= 1)
        {
            if (p == 0)
            {
                return double.NegativeInfinity;
            }
            if (p == 1)
            {
                return double.PositiveInfinity;
            }
            throw new ArgumentOutOfRangeException(nameof(p), p, "a probability lies in [0, 1]");
        }

        double[] a =
        [
            -3.969683028665376e+01, 2.209460984245205e+02, -2.759285104469687e+02,
            1.383577518672690e+02, -3.066479806614716e+01, 2.506628277459239e+00,
        ];
        double[] b =
        [
            -5.447609879822406e+01, 1.615858368580409e+02, -1.556989798598866e+02,
            6.680131188771972e+01, -1.328068155288572e+01,
        ];
        double[] c =
        [
            -7.784894002430293e-03, -3.223964580411365e-01, -2.400758277161838e+00,
            -2.549732539343734e+00, 4.374664141464968e+00, 2.938163982698783e+00,
        ];
        double[] d =
        [
            7.784695709041462e-03, 3.224671290700398e-01, 2.445134137142996e+00,
            3.754408661907416e+00,
        ];

        const double low = 0.02425;
        const double high = 1 - low;

        double x;
        if (p < low)
        {
            double q = Math.Sqrt(-2 * Math.Log(p));
            x = (((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5])
                / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
        }
        else if (p <= high)
        {
            double q = p - 0.5;
            double r = q * q;
            x = (((((a[0] * r + a[1]) * r + a[2]) * r + a[3]) * r + a[4]) * r + a[5]) * q
                / (((((b[0] * r + b[1]) * r + b[2]) * r + b[3]) * r + b[4]) * r + 1);
        }
        else
        {
            double q = Math.Sqrt(-2 * Math.Log(1 - p));
            x = -(((((c[0] * q + c[1]) * q + c[2]) * q + c[3]) * q + c[4]) * q + c[5])
                / ((((d[0] * q + d[1]) * q + d[2]) * q + d[3]) * q + 1);
        }

        // One Halley step. Newton would do, but Halley converges cubically and costs the same
        // single density evaluation, since the second derivative of the CDF is -x times the
        // first.
        double error = NormalCdf(x) - p;
        double density = NormalPdf(x);
        if (density > 0)
        {
            double u = error / density;
            x -= u / (1 + x * u / 2);
        }
        return x;
    }

    /// <summary>
    /// The gamma quantile, by bisection on the CDF from a Wilson-Hilferty starting point.
    /// </summary>
    /// <remarks>
    /// There is no closed form. The Wilson-Hilferty transform gives a good first guess by
    /// treating the cube root of a gamma variate as approximately normal; bracketing outwards
    /// from it and bisecting is slower than Newton and cannot diverge, which for a routine
    /// buried inside a simulation is the trade worth making.
    /// </remarks>
    public static double GammaQuantile(double shape, double rate, double p)
    {
        if (p <= 0)
        {
            return 0;
        }
        if (p >= 1)
        {
            return double.PositiveInfinity;
        }

        double normal = NormalQuantile(p);
        double approximation = shape * Math.Pow(1 - 1.0 / (9 * shape) + normal / (3 * Math.Sqrt(shape)), 3);
        double guess = Math.Max(approximation, 1e-12);

        double lower = guess / 2;
        double upper = guess * 2;

        while (RegularizedGammaLower(shape, lower) > p && lower > 1e-300)
        {
            lower /= 2;
        }
        while (RegularizedGammaLower(shape, upper) < p && upper < 1e300)
        {
            upper *= 2;
        }

        for (int i = 0; i < 200; i++)
        {
            double middle = 0.5 * (lower + upper);
            if (RegularizedGammaLower(shape, middle) < p)
            {
                lower = middle;
            }
            else
            {
                upper = middle;
            }
            if (upper - lower < 1e-14 * Math.Max(1, upper))
            {
                break;
            }
        }
        return 0.5 * (lower + upper) / rate;
    }
}
