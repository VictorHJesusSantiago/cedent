using Cedent.Numerics;
using Xunit;

namespace Cedent.Tests;

/// <summary>
/// The numerical foundation, checked against published values before anything is built on it.
/// </summary>
/// <remarks>
/// Every distribution in this library is a thin wrapper around one of these functions, so an
/// error here would appear everywhere at once and be attributed to whatever was being worked
/// on at the time. The values below come from standard references rather than from running
/// this code and writing down what it said.
/// </remarks>
public class SpecialFunctionsTests
{
    [Fact]
    public void LogGammaMatchesTheFactorials()
    {
        // Gamma(n) = (n-1)! for positive integers, which is the cleanest available check.
        Assert.Equal(0.0, SpecialFunctions.LogGamma(1), 12);
        Assert.Equal(0.0, SpecialFunctions.LogGamma(2), 12);
        Assert.Equal(Math.Log(24), SpecialFunctions.LogGamma(5), 12);
        Assert.Equal(Math.Log(362880), SpecialFunctions.LogGamma(10), 10);
    }

    [Fact]
    public void LogGammaMatchesTheHalfIntegerValues()
    {
        // Gamma(1/2) = sqrt(pi), and the recurrence gives the rest. These exercise the
        // reflection branch, which the integers do not.
        Assert.Equal(Math.Log(Math.Sqrt(Math.PI)), SpecialFunctions.LogGamma(0.5), 12);
        Assert.Equal(Math.Log(Math.Sqrt(Math.PI) / 2), SpecialFunctions.LogGamma(1.5), 12);
        Assert.Equal(Math.Log(3 * Math.Sqrt(Math.PI) / 4), SpecialFunctions.LogGamma(2.5), 12);
    }

    [Fact]
    public void LogGammaHandlesLargeArguments()
    {
        // Where the function itself would have overflowed a double many times over.
        // Cross-checked against Stirling's series, which agrees to eleven figures at this
        // size -- and note the offset: log Gamma(500) is log(499!), not log(500!).
        Assert.Equal(2605.1158503617335, SpecialFunctions.LogGamma(500), 6);
        Assert.Equal(SpecialFunctions.LogGamma(500) + Math.Log(500),
            SpecialFunctions.LogGamma(501), 9);
        Assert.True(double.IsFinite(SpecialFunctions.LogGamma(1e8)));
    }

    [Fact]
    public void IncompleteGammaReducesToTheExponential()
    {
        // P(1, x) = 1 - exp(-x). An identity, so it holds to full precision, and it covers
        // both the series branch and the continued fraction one.
        foreach (double x in new[] { 0.01, 0.5, 1.0, 2.0, 10.0, 40.0 })
        {
            Assert.Equal(1 - Math.Exp(-x), SpecialFunctions.RegularizedGammaLower(1, x), 12);
        }
    }

    [Fact]
    public void IncompleteGammaSumsToOneWithItsComplement()
    {
        foreach (double a in new[] { 0.3, 1.0, 4.5, 50.0 })
        {
            foreach (double x in new[] { 0.1, 1.0, 5.0, 60.0 })
            {
                double lower = SpecialFunctions.RegularizedGammaLower(a, x);
                double upper = SpecialFunctions.RegularizedGammaUpper(a, x);
                Assert.Equal(1.0, lower + upper, 12);
            }
        }
    }

    [Fact]
    public void ErrorFunctionMatchesPublishedValues()
    {
        Assert.Equal(0.0, SpecialFunctions.Erf(0), 15);
        Assert.Equal(0.8427007929497149, SpecialFunctions.Erf(1), 12);
        Assert.Equal(0.9953222650189527, SpecialFunctions.Erf(2), 12);
        Assert.Equal(-0.8427007929497149, SpecialFunctions.Erf(-1), 12);
    }

    [Fact]
    public void ComplementaryErrorFunctionKeepsItsDigitsInTheTail()
    {
        // The reason Erfc exists separately. Computing 1 - Erf(6) in double precision gives
        // exactly zero, because Erf(6) rounds to one -- and the tail is where a solvency
        // number lives.
        double tail = SpecialFunctions.Erfc(6);

        Assert.True(tail > 0, "the complement of the error function is never actually zero");
        // Compared as a ratio: an absolute tolerance is meaningless at this magnitude.
        Assert.Equal(1.0, tail / 2.1519736712498913e-17, 10);
        Assert.Equal(0.0, 1 - SpecialFunctions.Erf(6));
    }

    [Fact]
    public void NormalCdfMatchesPublishedValues()
    {
        Assert.Equal(0.5, SpecialFunctions.NormalCdf(0), 15);
        Assert.Equal(0.8413447460685429, SpecialFunctions.NormalCdf(1), 12);
        Assert.Equal(0.9750021048517795, SpecialFunctions.NormalCdf(1.96), 12);
        Assert.Equal(0.0013498980316301, SpecialFunctions.NormalCdf(-3), 12);
        Assert.Equal(0.9986501019683699, SpecialFunctions.NormalCdf(3), 12);
    }

    [Fact]
    public void NormalQuantileMatchesTheStandardCriticalValues()
    {
        // The numbers every statistics table opens with.
        Assert.Equal(0.0, SpecialFunctions.NormalQuantile(0.5), 12);
        Assert.Equal(1.6448536269514722, SpecialFunctions.NormalQuantile(0.95), 10);
        Assert.Equal(1.9599639845400545, SpecialFunctions.NormalQuantile(0.975), 10);
        Assert.Equal(2.3263478740408408, SpecialFunctions.NormalQuantile(0.99), 10);
        Assert.Equal(2.5758293035489004, SpecialFunctions.NormalQuantile(0.995), 10);
    }

    [Fact]
    public void NormalQuantileIsAccurateFarIntoTheTail()
    {
        // The 99.5th percentile is where Solvency II sets capital, and a one-in-ten-thousand
        // return period is a routine reinsurance question. The refinement step in the
        // implementation exists for exactly this: the bare rational approximation is good to
        // about 1e-9, which is visible in the money once it is pushed through an exponential.
        foreach (double p in new[] { 0.995, 0.999, 0.9999, 1e-4, 1e-8, 1e-12 })
        {
            double x = SpecialFunctions.NormalQuantile(p);
            double recovered = SpecialFunctions.NormalCdf(x);

            Assert.True(Math.Abs(recovered - p) < 1e-15 + 1e-13 * p,
                $"round trip at p = {p} came back as {recovered}, an error of {recovered - p}");
        }
    }

    [Fact]
    public void NormalQuantileIsSymmetric()
    {
        foreach (double p in new[] { 0.001, 0.05, 0.2, 0.4 })
        {
            Assert.Equal(-SpecialFunctions.NormalQuantile(p),
                SpecialFunctions.NormalQuantile(1 - p), 10);
        }
    }

    [Fact]
    public void NormalQuantileRejectsWhatIsNotAProbability()
    {
        Assert.Equal(double.NegativeInfinity, SpecialFunctions.NormalQuantile(0));
        Assert.Equal(double.PositiveInfinity, SpecialFunctions.NormalQuantile(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpecialFunctions.NormalQuantile(1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpecialFunctions.NormalQuantile(-0.1));
    }

    [Fact]
    public void IncompleteBetaMatchesTheClosedFormCases()
    {
        // I_x(1, 1) = x, and I_x(1, b) = 1 - (1-x)^b. Both are exact, so any deviation is the
        // continued fraction misbehaving rather than a tolerance question.
        foreach (double x in new[] { 0.1, 0.35, 0.5, 0.8, 0.99 })
        {
            Assert.Equal(x, SpecialFunctions.RegularizedIncompleteBeta(1, 1, x), 12);
            Assert.Equal(1 - Math.Pow(1 - x, 3),
                SpecialFunctions.RegularizedIncompleteBeta(1, 3, x), 12);
            Assert.Equal(Math.Pow(x, 4),
                SpecialFunctions.RegularizedIncompleteBeta(4, 1, x), 12);
        }
    }

    [Fact]
    public void IncompleteBetaIsSymmetricUnderSwapping()
    {
        // I_x(a, b) = 1 - I_{1-x}(b, a). The implementation uses this identity internally to
        // pick a converging branch, so the test also confirms the two branches agree.
        foreach (double x in new[] { 0.05, 0.3, 0.5, 0.7, 0.95 })
        {
            double direct = SpecialFunctions.RegularizedIncompleteBeta(2.5, 6.5, x);
            double reflected = 1 - SpecialFunctions.RegularizedIncompleteBeta(6.5, 2.5, 1 - x);
            Assert.Equal(direct, reflected, 12);
        }
    }

    [Fact]
    public void GammaQuantileInvertsTheGammaCdf()
    {
        foreach (double shape in new[] { 0.5, 1.0, 3.0, 20.0 })
        {
            foreach (double p in new[] { 0.01, 0.25, 0.5, 0.9, 0.99, 0.999 })
            {
                double x = SpecialFunctions.GammaQuantile(shape, 2.0, p);
                double recovered = SpecialFunctions.RegularizedGammaLower(shape, 2.0 * x);
                Assert.Equal(p, recovered, 8);
            }
        }
    }

    [Fact]
    public void GammaQuantileWithShapeOneIsTheExponential()
    {
        // A closed form to check against: the gamma with shape one is the exponential.
        foreach (double p in new[] { 0.1, 0.5, 0.9, 0.999 })
        {
            double expected = -Math.Log(1 - p) / 3.0;
            Assert.Equal(expected, SpecialFunctions.GammaQuantile(1.0, 3.0, p), 8);
        }
    }
}
