using Cedent.Distributions;
using Cedent.Numerics;
using Cedent.Risk;
using Cedent.Simulation;
using Xunit;

namespace Cedent.Tests;

/// <summary>
/// The aggregate loss model, checked against an exact answer.
/// </summary>
/// <remarks>
/// <para>
/// A Monte Carlo aggregate loss engine is very easy to write in a way that is subtly wrong. A
/// claim count drawn once too often, a layer applied to the wrong quantity, a variance that
/// comes out plausible and is not the right one -- none of it shows, because the output is
/// random and there is nothing to compare it against.
/// </para>
/// <para>
/// So there is something to compare it against. Panjer's recursion computes the aggregate
/// distribution exactly, by a completely different route that draws no random numbers at all,
/// and the two must agree. Where the compound moment formulas also give a closed form, that is
/// a third independent answer.
/// </para>
/// </remarks>
public class AggregateLossTests
{
    [Fact]
    public void CompoundMomentsFollowTheStandardFormulas()
    {
        // E[S] = E[N] E[X] and Var[S] = E[N] Var[X] + Var[N] E[X]^2. The second term is the one
        // that gets left out, and leaving it out understates the spread of the annual result by
        // whichever share of the variance the claim count contributes.
        var frequency = new Poisson(120);
        var severity = Lognormal.FromMoments(25_000, 60_000);
        var model = new CollectiveRiskModel(frequency, severity);

        Assert.Equal(120 * 25_000.0, model.ExpectedLoss, 6);

        double expectedVariance = 120 * severity.Variance + 120 * 25_000.0 * 25_000.0;
        Assert.Equal(expectedVariance, model.VarianceOfLoss, 2);

        // For a compound Poisson the whole thing collapses to lambda * E[X^2], which is a
        // genuinely independent route to the same number.
        double secondMoment = severity.Variance + severity.Mean * severity.Mean;
        Assert.Equal(120 * secondMoment, model.VarianceOfLoss, 2);
    }

    [Fact]
    public void PanjerPreservesTheMeanExactly()
    {
        // The discretisation matches the first moment by construction, so the lattice mean is
        // the true mean whatever the span. That is the whole reason for using local moment
        // matching rather than simply assigning each cell the probability of falling into it,
        // which shifts the mean systematically on a skewed severity.
        var frequency = new Poisson(8);
        var severity = new Exponential(10_000);
        var model = new CollectiveRiskModel(frequency, severity);

        foreach (double span in new[] { 500.0, 1_000.0, 2_500.0 })
        {
            AggregateLattice lattice = PanjerRecursion.Compute(frequency, severity, span);
            Assert.True(Math.Abs(lattice.Mean - model.ExpectedLoss) < 1e-4 * model.ExpectedLoss,
                $"span {span}: lattice mean {lattice.Mean:N2} against {model.ExpectedLoss:N2}");
        }
    }

    [Fact]
    public void PanjerMomentsMatchTheClosedForms()
    {
        foreach (IFrequencyDistribution frequency in new IFrequencyDistribution[]
                 {
                     new Poisson(15), new NegativeBinomial(5, 2), new Binomial(60, 0.2),
                 })
        {
            var severity = new Exponential(20_000);
            var model = new CollectiveRiskModel(frequency, severity);
            AggregateLattice lattice = PanjerRecursion.Compute(frequency, severity, 1_000);

            Assert.True(Math.Abs(lattice.Mean - model.ExpectedLoss) < 1e-3 * model.ExpectedLoss,
                $"{frequency.Name}: mean {lattice.Mean:N2} against {model.ExpectedLoss:N2}");
            Assert.True(
                Math.Abs(lattice.StandardDeviation - model.StandardDeviationOfLoss)
                    < 5e-3 * model.StandardDeviationOfLoss,
                $"{frequency.Name}: sd {lattice.StandardDeviation:N2} "
                + $"against {model.StandardDeviationOfLoss:N2}");
        }
    }

    [Fact]
    public void SimulationAgreesWithPanjerAcrossTheWholeDistribution()
    {
        // The central test in this file. Two entirely different algorithms -- one exact and
        // deterministic, one random -- have to produce the same distribution, not merely the
        // same mean.
        var frequency = new Poisson(25);
        var severity = Lognormal.FromMoments(8_000, 16_000);

        AggregateLattice exact = PanjerRecursion.Compute(frequency, severity, 500);
        LossDistribution simulated = new MonteCarloEngine(400_000, seed: 7)
            .Run(new CollectiveRiskModel(frequency, severity));

        Assert.True(Math.Abs(simulated.Mean - exact.Mean) < 4 * simulated.StandardError,
            $"means differ: simulated {simulated.Mean:N0}, exact {exact.Mean:N0}, "
            + $"standard error {simulated.StandardError:N0}");

        foreach (double p in new[] { 0.10, 0.25, 0.50, 0.75, 0.90, 0.95, 0.99, 0.995 })
        {
            double exactVar = exact.ValueAtRisk(p);
            double simulatedVar = simulated.ValueAtRisk(p);
            double tolerance = Math.Max(4 * simulated.ValueAtRiskStandardError(p), 2 * 500);

            Assert.True(Math.Abs(simulatedVar - exactVar) < tolerance,
                $"the {p:P1} quantile: simulated {simulatedVar:N0}, exact {exactVar:N0}, "
                + $"tolerance {tolerance:N0}");
        }
    }

    [Fact]
    public void SimulationAgreesWithPanjerOnAnAggregateStopLoss()
    {
        // An aggregate stop loss is a functional of the whole distribution, not of one point of
        // it, so agreeing here is a stronger statement than agreeing on a quantile.
        var frequency = new NegativeBinomial(10, 1.5);
        var severity = new Pareto(2.8, 40_000);

        AggregateLattice exact = PanjerRecursion.Compute(frequency, severity, 1_000);
        var model = new CollectiveRiskModel(frequency, severity);
        LossDistribution simulated = new MonteCarloEngine(500_000, seed: 11).Run(model);

        foreach ((double attachment, double limit) in new[]
                 {
                     (500_000.0, 500_000.0), (1_000_000.0, 1_000_000.0), (2_000_000.0, 3_000_000.0),
                 })
        {
            double exactCost = exact.ExpectedLossInLayer(attachment, limit);
            double simulatedCost = simulated.Outcomes
                .Average(loss => Math.Min(Math.Max(loss - attachment, 0), limit));

            double tolerance = Math.Max(0.03 * Math.Max(exactCost, 1), 500);
            Assert.True(Math.Abs(simulatedCost - exactCost) < tolerance,
                $"{limit:N0} xs {attachment:N0}: simulated {simulatedCost:N0}, "
                + $"exact {exactCost:N0}");
        }
    }

    [Fact]
    public void SimulatedMomentsMatchTheClosedFormMoments()
    {
        var frequency = new NegativeBinomial(20, 0.8);
        var severity = GammaSeverity.FromMoments(12_000, 20_000);
        var model = new CollectiveRiskModel(frequency, severity);

        LossDistribution simulated = new MonteCarloEngine(500_000, seed: 3).Run(model);

        Assert.True(Math.Abs(simulated.Mean - model.ExpectedLoss) < 4 * simulated.StandardError,
            $"simulated {simulated.Mean:N0}, expected {model.ExpectedLoss:N0}");
        Assert.True(
            Math.Abs(simulated.StandardDeviation - model.StandardDeviationOfLoss)
                < 0.02 * model.StandardDeviationOfLoss,
            $"simulated sd {simulated.StandardDeviation:N0}, "
            + $"expected {model.StandardDeviationOfLoss:N0}");
    }

    [Fact]
    public void PanjerRefusesAFrequencyItCannotHandle()
    {
        // A point mass has no (a, b, 0) recurrence. Silently producing something would be much
        // worse than refusing: the result would be a perfectly plausible aggregate distribution
        // that is not the right one.
        var exception = Assert.Throws<ArgumentException>(
            () => PanjerRecursion.Compute(new FixedCount(5), new Exponential(1_000), 100));

        Assert.Contains("(a, b, 0)", exception.Message);
    }

    [Fact]
    public void PanjerRefusesToReportALatticeThatLostItsTail()
    {
        // If the lattice stops before the distribution does, every tail measure taken from it
        // is understated -- silently, and in the direction that makes the risk look smaller.
        var frequency = new Poisson(3);
        var severity = new Pareto(1.05, 100_000);

        Assert.ThrowsAny<Exception>(
            () => PanjerRecursion.Compute(frequency, severity, 1_000, maximumProbabilityLeftOut: 1e-14));
    }

    // ------------------------------------------------------------------ layered severity

    [Fact]
    public void ALayeredSeverityHasTheLayerCostAsItsMean()
    {
        var severity = Lognormal.FromMoments(50_000, 150_000);

        foreach ((double attachment, double limit) in new[]
                 {
                     (0.0, 100_000.0), (25_000.0, 250_000.0), (500_000.0, 500_000.0),
                 })
        {
            var layered = new LayeredSeverity(severity, attachment, limit);
            Assert.Equal(severity.LayerExpectedValue(attachment, limit), layered.Mean, 6);
        }
    }

    [Fact]
    public void ALayeredSeveritySamplesToItsOwnMean()
    {
        // The closed form and the sampler have to agree, and they are written independently:
        // one is a difference of limited expected values, the other clamps a draw.
        var random = new RandomSource(4711);
        var layered = new LayeredSeverity(Lognormal.FromMoments(50_000, 150_000), 100_000, 400_000);

        const int draws = 500_000;
        double sum = 0;
        for (int i = 0; i < draws; i++)
        {
            double claim = layered.Sample(random);
            Assert.InRange(claim, 0, 400_000);
            sum += claim;
        }

        double sampled = sum / draws;
        double tolerance = 4 * layered.StandardDeviation() / Math.Sqrt(draws);
        Assert.True(Math.Abs(sampled - layered.Mean) < tolerance,
            $"sampled {sampled:N2}, closed form {layered.Mean:N2}, tolerance {tolerance:N2}");
    }

    [Fact]
    public void ALayeredSeverityKeepsTheClaimsThatDoNotReachIt()
    {
        // Claims below the deductible become zero rather than disappearing, so that the claim
        // count keeps meaning the same thing. The mass at zero is exactly the probability of
        // not piercing.
        var severity = new Exponential(10_000);
        var layered = new LayeredSeverity(severity, 20_000, 50_000);

        Assert.Equal(severity.Cdf(20_000), layered.Cdf(0), 12);
        Assert.Equal(severity.Survival(20_000), layered.HitProbability, 12);
        Assert.Equal(severity.Survival(70_000), layered.ExhaustionProbability, 12);

        // And the two conventions agree on the aggregate, which is the thing that matters:
        // ground-up frequency with a zero-inflated severity, against thinned frequency with a
        // conditional severity.
        var groundUp = new CollectiveRiskModel(new Poisson(10), layered);
        double thinnedRate = 10 * layered.HitProbability;
        double conditionalMean = layered.Mean / layered.HitProbability;

        Assert.Equal(groundUp.ExpectedLoss, thinnedRate * conditionalMean, 6);
    }

    [Fact]
    public void ALayeredParetoIsFiniteWhereTheParetoIsNot()
    {
        // alpha below two, so the underlying variance does not exist. The layer's does, and it
        // is what a reinsurer needs in order to load for volatility.
        var severity = new Pareto(1.4, 200_000);
        var layered = new LayeredSeverity(severity, 1_000_000, 4_000_000);

        Assert.Equal(double.PositiveInfinity, severity.Variance);
        Assert.True(double.IsFinite(layered.Variance) && layered.Variance > 0,
            $"the layer variance came back as {layered.Variance}");
        Assert.True(layered.StandardDeviation() < 4_000_000);
    }

    [Fact]
    public void LayeringTwiceIsTheSameAsLayeringOnce()
    {
        // A 500k xs 500k layer of a policy already capped at 2m is a 500k xs 500k layer. The
        // decorator has to compose, because reinsurance programmes stack.
        var severity = Lognormal.FromMoments(80_000, 200_000);
        var capped = new LayeredSeverity(severity, 0, 2_000_000);
        var stacked = new LayeredSeverity(capped, 500_000, 500_000);
        var direct = new LayeredSeverity(severity, 500_000, 500_000);

        Assert.Equal(direct.Mean, stacked.Mean, 6);
    }

    // ------------------------------------------------------------------ the engine

    [Fact]
    public void TheSameSeedGivesTheSameSimulation()
    {
        var model = new CollectiveRiskModel(new Poisson(30), new Exponential(5_000));

        LossDistribution first = new MonteCarloEngine(50_000, seed: 99).Run(model);
        LossDistribution second = new MonteCarloEngine(50_000, seed: 99).Run(model);

        Assert.Equal(first.Mean, second.Mean, 10);
        Assert.Equal(first.ValueAtRisk(0.995), second.ValueAtRisk(0.995), 10);
    }

    [Fact]
    public void ParallelAndSerialRunsAgreeExactlyToTheLastDigit()
    {
        // Not approximately. Each trial gets its own generator, derived from the seed and the
        // trial index and nothing else, so the answer cannot depend on how the work was
        // divided. A shared generator behind a lock would be reproducible only for a fixed
        // thread count on a fixed schedule, which is not reproducible.
        var model = new CollectiveRiskModel(new NegativeBinomial(8, 1.2), new Pareto(2.2, 30_000));

        LossDistribution parallel = new MonteCarloEngine(60_000, seed: 42, parallel: true).Run(model);
        LossDistribution serial = new MonteCarloEngine(60_000, seed: 42, parallel: false).Run(model);

        Assert.Equal(parallel.Mean, serial.Mean);
        Assert.Equal(parallel.Maximum, serial.Maximum);
        for (int i = 0; i < parallel.Trials; i += 997)
        {
            Assert.Equal(parallel.Outcomes[i], serial.Outcomes[i]);
        }
    }

    [Fact]
    public void MultiwayRunsKeepTheYearsAligned()
    {
        // Three separate simulations would give three correct marginal distributions and
        // destroy every relationship between them -- the net would not be the gross minus the
        // ceded in any single year, which is the only thing a reinsurance analysis is about.
        var model = new CollectiveRiskModel(new Poisson(20), new Exponential(50_000));

        MultiwayResult result = new MonteCarloEngine(50_000, seed: 5).RunMultiway(3, (random, output) =>
        {
            double gross = model.SampleAggregate(random);
            double ceded = Math.Min(Math.Max(gross - 1_200_000, 0), 2_000_000);

            output[0] = gross;
            output[1] = ceded;
            output[2] = gross - ceded;
        });

        for (int i = 0; i < result.Series(0).Count; i += 137)
        {
            Assert.Equal(result.Series(0)[i], result.Series(1)[i] + result.Series(2)[i], 6);
        }

        Assert.True(result.Correlation(0, 1) > 0.5,
            "a stop loss should respond in the years that hurt");
    }

    [Fact]
    public void TheEngineSaysHowManyTrialsAreNeeded()
    {
        // Worth knowing before a run rather than after. The square-root law is unforgiving: a
        // book with a coefficient of variation of three needs well over a million years to pin
        // its mean to within half a percent.
        int forVolatileBook = MonteCarloEngine.TrialsForRelativeError(3.0, 0.005);
        int forStableBook = MonteCarloEngine.TrialsForRelativeError(0.3, 0.005);

        Assert.True(forVolatileBook > 1_000_000, $"got {forVolatileBook:N0}");
        Assert.Equal(100, (double)forVolatileBook / forStableBook, 0);
    }

    [Fact]
    public void TailValueAtRiskIsAlwaysAtLeastValueAtRisk()
    {
        // The reason solvency regimes prefer it: value at risk says where the threshold is and
        // nothing about what lies beyond it.
        LossDistribution simulated = new MonteCarloEngine(200_000, seed: 17)
            .Run(new CollectiveRiskModel(new Poisson(5), new Pareto(1.8, 100_000)));

        foreach (double p in new[] { 0.9, 0.99, 0.995, 0.999 })
        {
            Assert.True(simulated.TailValueAtRisk(p) >= simulated.ValueAtRisk(p),
                $"at {p:P1}, TVaR {simulated.TailValueAtRisk(p):N0} "
                + $"is below VaR {simulated.ValueAtRisk(p):N0}");
        }

        Assert.True(simulated.TailSeverity(0.995) > 1.2,
            "a Pareto tail should be considerably worse beyond the threshold than at it");
    }

    [Fact]
    public void TheQuantileStandardErrorStaysSensibleInTheTail()
    {
        // The estimator's own window has to shrink as it approaches the end of the
        // distribution. A flat window reaches past the last observation, the finite difference
        // picks up the single worst simulated year, the density comes out near zero and the
        // standard error is reported as larger than the quantile itself -- an alarming number
        // produced entirely by the estimator, in exactly the tail somebody is asking about.
        LossDistribution simulated = new MonteCarloEngine(200_000, seed: 31)
            .Run(new CollectiveRiskModel(
                NegativeBinomial.FromMeanAndDispersion(45, 1.6),
                Lognormal.FromMoments(60_000, 180_000)));

        foreach (double p in new[] { 0.5, 0.9, 0.99, 0.995, 0.999 })
        {
            double value = simulated.ValueAtRisk(p);
            double error = simulated.ValueAtRiskStandardError(p);

            Assert.True(double.IsFinite(error) && error > 0, $"at {p:P1} the error was {error}");
            Assert.True(error < value / 4,
                $"at {p:P1} the quantile is {value:N0} and its standard error {error:N0}, "
                + "which is not a usable statement about anything");
        }

        // And it does grow as the tail thins, which is the fact it exists to convey.
        Assert.True(simulated.ValueAtRiskStandardError(0.999)
            > simulated.ValueAtRiskStandardError(0.5));
    }

    [Fact]
    public void ReturnPeriodsAndExceedanceProbabilitiesAreConsistent()
    {
        LossDistribution simulated = new MonteCarloEngine(100_000, seed: 23)
            .Run(new CollectiveRiskModel(new Poisson(12), new Exponential(25_000)));

        foreach (double years in new[] { 10.0, 50.0, 200.0 })
        {
            double loss = simulated.LossAtReturnPeriod(years);
            double recovered = simulated.ReturnPeriod(loss);

            Assert.True(Math.Abs(recovered - years) < years * 0.1,
                $"a {years}-year loss of {loss:N0} came back as a {recovered:N1}-year event");
        }
    }
}
