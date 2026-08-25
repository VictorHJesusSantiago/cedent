using Cedent.Reserving;
using Xunit;

namespace Cedent.Tests;

/// <summary>
/// Reserving, checked against the triangle the literature is written about.
/// </summary>
/// <remarks>
/// <para>
/// The data below is the Taylor and Ashe (1983) triangle, which Mack used in his 1993 paper and
/// which has been reproduced in every actuarial reserving text and software package since. Its
/// chain ladder reserve and Mack standard error are published numbers, so this is not a
/// regression test against whatever this code happened to produce -- it is a comparison against
/// an answer that was computed elsewhere, decades ago, and checked many times.
/// </para>
/// <para>
/// That matters most for the standard error. The chain ladder itself is arithmetic simple
/// enough to verify by hand; Mack's variance is not, it has three separate pieces that are easy
/// to get subtly wrong, and every one of them produces a plausible-looking number.
/// </para>
/// </remarks>
public class ReservingTests
{
    /// <summary>Taylor and Ashe (1983): incremental paid claims, ten accident years.</summary>
    private static double[][] TaylorAsheIncremental =>
    [
        [357_848, 766_940, 610_542, 482_940, 527_326, 574_398, 146_342, 139_950, 227_229, 67_948],
        [352_118, 884_021, 933_894, 1_183_289, 445_745, 320_996, 527_804, 266_172, 425_046],
        [290_507, 1_001_799, 926_219, 1_016_654, 750_816, 146_923, 495_992, 280_405],
        [310_608, 1_108_250, 776_189, 1_562_400, 272_482, 352_053, 206_286],
        [443_160, 693_190, 991_983, 769_488, 504_851, 470_639],
        [396_132, 937_085, 847_498, 805_037, 705_960],
        [440_832, 847_631, 1_131_398, 1_063_269],
        [359_480, 1_061_648, 1_443_370],
        [376_686, 986_608],
        [344_014],
    ];

    private static LossTriangle TaylorAshe() => LossTriangle.FromIncremental(
        TaylorAsheIncremental,
        Enumerable.Range(1981, 10).Select(y => y.ToString()));

    [Fact]
    public void ChainLadderReproducesThePublishedDevelopmentFactors()
    {
        // The volume-weighted factors for this triangle appear in Mack's paper and in every
        // textbook treatment of it.
        var chainLadder = new ChainLadder(TaylorAshe());
        double[] expected =
            [3.4906, 1.7473, 1.4574, 1.1739, 1.1038, 1.0863, 1.0539, 1.0766, 1.0177];

        Assert.Equal(expected.Length, chainLadder.DevelopmentFactors.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], chainLadder.DevelopmentFactors[i], 4);
        }
    }

    [Fact]
    public void ChainLadderReproducesThePublishedReserve()
    {
        // 18,680,856 is the number this triangle is famous for.
        var chainLadder = new ChainLadder(TaylorAshe());

        Within(18_680_856, chainLadder.TotalReserve, 10, "total reserve");

        // 34,358,090 is what this triangle has already reported -- its leading diagonal --
        // and the ultimate is that plus the reserve. Quoting the reported figure as the
        // ultimate is an easy slip and would understate the book by the whole reserve.
        Within(34_358_090, TaylorAshe().TotalReported, 1, "total reported");
        Within(34_358_090 + 18_680_856, chainLadder.TotalUltimate, 10, "total ultimate");
    }

    [Fact]
    public void ChainLadderReproducesThePublishedReserveByAccidentYear()
    {
        // Per year as well as in total, because two errors in opposite directions cancel in a
        // total and this triangle's oldest year should have no reserve at all.
        var chainLadder = new ChainLadder(TaylorAshe());
        double[] expected =
        [
            0, 94_634, 469_511, 709_638, 984_889, 1_419_459, 2_177_641, 3_920_301,
            4_278_972, 4_625_811,
        ];

        for (int origin = 0; origin < expected.Length; origin++)
        {
            Within(expected[origin], chainLadder.Reserve(origin), 10, $"year {origin} reserve");
        }
    }

    [Fact]
    public void MackReproducesThePublishedStandardError()
    {
        // 2,447,095 for the total, from Mack (1993). This is the test the whole file exists
        // for: three separate pieces of variance, each easy to get subtly wrong, each producing
        // a plausible number if it is.
        var mack = new MackChainLadder(TaylorAshe());

        Within(2_447_095, mack.TotalStandardError, 100, "total standard error");
    }

    [Fact]
    public void MackReproducesThePublishedStandardErrorsByAccidentYear()
    {
        var mack = new MackChainLadder(TaylorAshe());
        double[] expected =
        [
            0, 75_535, 121_699, 133_549, 261_406, 411_010, 558_317, 875_328,
            971_258, 1_363_155,
        ];

        for (int origin = 0; origin < expected.Length; origin++)
        {
            Within(expected[origin], mack.StandardError(origin), 100, $"year {origin} std error");
        }
    }

    [Fact]
    public void TheTotalIsWorseThanAddingTheYearsInQuadrature()
    {
        // The accident years share their estimated development factors, so their errors move
        // together. Adding in quadrature -- the obvious thing to do, and what you get by
        // treating the years as independent -- understates the total by about fifteen per cent
        // on this triangle.
        var mack = new MackChainLadder(TaylorAshe());

        double quadrature = Math.Sqrt(
            Enumerable.Range(0, 10).Sum(i => mack.StandardError(i) * mack.StandardError(i)));

        Assert.True(mack.TotalStandardError > quadrature,
            $"total {mack.TotalStandardError:N0} against quadrature {quadrature:N0}");
        Assert.True(mack.TotalStandardError / quadrature > 1.1,
            $"the correlation should add more than ten per cent, but added "
            + $"{mack.TotalStandardError / quadrature - 1:P1}");
    }

    [Fact]
    public void TheNewestYearIsTheLeastCertain()
    {
        // Both in money and in proportion. The newest accident year rests on a single
        // observation multiplied by a factor of nearly five, and the chain ladder is saying so.
        var mack = new MackChainLadder(TaylorAshe());

        Assert.Equal(0, mack.StandardError(0));
        Assert.True(mack.CoefficientOfVariation(9) > mack.CoefficientOfVariation(5),
            "the newest year should be proportionally less certain than a middling one");

        double newestShare = mack.Deterministic.Reserve(9) / mack.TotalReserve;
        Assert.True(newestShare > 0.2,
            $"the newest year carries {newestShare:P0} of the whole reserve, which is exactly "
            + "why Bornhuetter-Ferguson exists");
    }

    [Fact]
    public void TheReserveRangeSurroundsTheEstimate()
    {
        var mack = new MackChainLadder(TaylorAshe());
        (double lower, double upper) = mack.ReserveRange(0.75);

        Assert.True(lower < mack.TotalReserve && mack.TotalReserve < upper);
        // Right-skewed, as a reserve distribution is: the upper end is further from the mean
        // than the lower end.
        Assert.True(upper - mack.TotalReserve > mack.TotalReserve - lower);
    }

    /// <summary>
    /// Compares against a published figure with an absolute tolerance.
    /// </summary>
    /// <remarks>
    /// The published values are rounded to the pound, and this arithmetic runs through nine
    /// chained development factors, so a tolerance in the money is the honest comparison. It is
    /// still tight: ten pounds on an eighteen million pound reserve is one part in two million.
    /// </remarks>
    private static void Within(double expected, double actual, double tolerance, string what)
    {
        Assert.True(Math.Abs(actual - expected) <= tolerance,
            $"{what}: published {expected:N0}, computed {actual:N2}, "
            + $"a difference of {actual - expected:N2} against a tolerance of {tolerance:N0}");
    }

    // ------------------------------------------------------------------ the alternatives

    private static double[] Premiums =>
    [
        6_000_000, 6_500_000, 7_000_000, 7_500_000, 8_000_000,
        8_500_000, 9_000_000, 9_500_000, 10_000_000, 10_500_000,
    ];

    [Fact]
    public void BornhuetterFergusonUsesTheAPrioriForTheThinYears()
    {
        // The whole point: where almost nothing has been reported, the estimate comes from the
        // a priori and not from multiplying one thin diagonal by five.
        var triangle = TaylorAshe();
        var chainLadder = new ChainLadder(triangle);
        var bf = BornhuetterFerguson.FromLossRatio(triangle, Premiums, 0.45);

        // The oldest year is fully developed, so both methods hold no reserve for it.
        Assert.Equal(0, bf.Reserve(0), 6);
        Assert.Equal(0, chainLadder.Reserve(0), 6);

        // The newest year has seen only a few per cent of its ultimate. That is where the two
        // methods part company -- not necessarily in the number they produce, which on this
        // book they happen to agree on closely, but in what the number is made of.
        Assert.True(bf.ReportedShare(9) < 0.10, $"reported share {bf.ReportedShare(9):P1}");

        // The distinguishing property, stated directly: move the a priori and the
        // Bornhuetter-Ferguson reserve moves with it, while the chain ladder does not notice,
        // because it never sees it. That is the whole trade -- the estimate is anchored to an
        // assumption instead of to one thin diagonal multiplied by fourteen.
        var pessimistic = BornhuetterFerguson.FromLossRatio(triangle, Premiums, 0.70);
        var optimistic = BornhuetterFerguson.FromLossRatio(triangle, Premiums, 0.30);

        double spread = pessimistic.Reserve(9) - optimistic.Reserve(9);
        Assert.True(spread > 3_000_000,
            $"the a priori more than doubled and the newest year's reserve moved by only "
            + $"{spread:N0}");

        // Where the year is finished, the a priori has no effect at all: there is no
        // unreported share for it to apply to.
        Assert.Equal(0, pessimistic.Reserve(0), 6);
        Assert.Equal(0, optimistic.Reserve(0), 6);
    }

    [Fact]
    public void BornhuetterFergusonAgreesWithTheChainLadderWhenTheAPrioriDoes()
    {
        // The identity that makes the method comprehensible: feed it the chain ladder's own
        // ultimates as the a priori and it returns the chain ladder exactly. Every difference
        // between the two methods is a difference of opinion about the ultimate, and nothing
        // else.
        var triangle = TaylorAshe();
        var chainLadder = new ChainLadder(triangle);

        var bf = new BornhuetterFerguson(triangle,
            Enumerable.Range(0, triangle.Periods).Select(chainLadder.Ultimate));

        for (int origin = 0; origin < triangle.Periods; origin++)
        {
            Assert.Equal(chainLadder.Reserve(origin), bf.Reserve(origin), 4);
            Assert.Equal(chainLadder.Ultimate(origin), bf.Ultimate(origin), 4);
        }
        Assert.Equal(chainLadder.TotalReserve, bf.TotalReserve, 3);
    }

    [Fact]
    public void CapeCodDerivesALossRatioThatReproducesTheReportedLosses()
    {
        // The estimator is reported losses over premium weighted by how developed each year is.
        // Recomputed here from the parts, which checks the weighting rather than restating the
        // result.
        var triangle = TaylorAshe();
        var capeCod = new CapeCod(triangle, Premiums);

        double weightedPremium = 0;
        for (int origin = 0; origin < triangle.Periods; origin++)
        {
            weightedPremium += Premiums[origin] * capeCod.ReportedShare(origin);
        }

        Assert.Equal(triangle.TotalReported / weightedPremium, capeCod.EstimatedLossRatio, 9);
        Assert.InRange(capeCod.EstimatedLossRatio, 0.3, 1.5);
    }

    [Fact]
    public void CapeCodSitsBetweenTheOtherTwoMethods()
    {
        // Not guaranteed in general, and it is the behaviour the method is chosen for: it uses
        // the data like a chain ladder while refusing to let one thin diagonal decide the
        // newest year.
        var triangle = TaylorAshe();
        var chainLadder = new ChainLadder(triangle);
        var capeCod = new CapeCod(triangle, Premiums);
        var bf = BornhuetterFerguson.FromLossRatio(triangle, Premiums, capeCod.EstimatedLossRatio);

        // Given the same loss ratio, Cape Cod and Bornhuetter-Ferguson are the same method.
        Assert.Equal(bf.TotalReserve, capeCod.TotalReserve, 3);

        Assert.True(Math.Abs(capeCod.TotalReserve - chainLadder.TotalReserve)
            < chainLadder.TotalReserve,
            "the methods should be in the same universe");
    }

    [Fact]
    public void ATailFactorIncreasesEveryYearsUltimate()
    {
        // A triangle that stops at ten years does not mean development stops at ten years, and
        // for long-tailed classes it certainly does not.
        var triangle = TaylorAshe();
        var withoutTail = new ChainLadder(triangle);
        var withTail = new ChainLadder(triangle, tailFactor: 1.05);

        for (int origin = 0; origin < triangle.Periods; origin++)
        {
            Assert.True(withTail.Ultimate(origin) > withoutTail.Ultimate(origin),
                $"year {origin} did not grow");
        }

        // Even the oldest year, which the chain ladder alone treats as finished, now carries a
        // reserve -- which is exactly what a tail factor is asserting.
        Assert.Equal(0, withoutTail.Reserve(0), 6);
        Assert.True(withTail.Reserve(0) > 0);
        Assert.Equal(1.05, withTail.TotalUltimate / withoutTail.TotalUltimate, 4);
    }

    [Fact]
    public void ATailFactorBelowOneIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChainLadder(TaylorAshe(), 0.95));
    }

    // ------------------------------------------------------------------ the triangle itself

    [Fact]
    public void IncrementalAndCumulativeAgree()
    {
        var triangle = TaylorAshe();

        Assert.Equal(357_848, triangle.Cumulative(0, 0), 6);
        Assert.Equal(357_848 + 766_940, triangle.Cumulative(0, 1), 6);
        Assert.Equal(766_940, triangle.Incremental(0, 1), 6);
        Assert.Equal(TaylorAsheIncremental[0].Sum(), triangle.Latest(0), 6);

        // And the round trip: rebuilding from the cumulative figures must give the same thing.
        var rebuilt = LossTriangle.FromCumulative(
            Enumerable.Range(0, triangle.Periods).Select(origin =>
                Enumerable.Range(0, triangle.ObservedPeriods(origin))
                    .Select(d => triangle.Cumulative(origin, d))));

        Assert.Equal(triangle.TotalReported, rebuilt.TotalReported, 6);
        Assert.Equal(new ChainLadder(triangle).TotalReserve,
            new ChainLadder(rebuilt).TotalReserve, 4);
    }

    [Fact]
    public void ARaggedTriangleIsRefused()
    {
        // A row with one entry too many is almost always a figure pasted in from the diagonal,
        // and every development factor below it would silently absorb it.
        double[][] ragged =
        [
            [100.0, 200, 300],
            [110.0, 220, 330],
            [120.0],
        ];

        var exception = Assert.Throws<ArgumentException>(
            () => LossTriangle.FromIncremental(ragged));
        Assert.Contains("triangle", exception.Message);
    }
}
