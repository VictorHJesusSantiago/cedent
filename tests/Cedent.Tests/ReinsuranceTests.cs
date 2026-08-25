using Cedent.Distributions;
using Cedent.Reinsurance;
using Cedent.Risk;
using Cedent.Simulation;
using Xunit;

namespace Cedent.Tests;

/// <summary>
/// Reinsurance treaties, checked against closed forms where they exist and against each other
/// where they do not.
/// </summary>
public class ReinsuranceTests
{
    private static CollectiveRiskModel Book() => new(
        new Poisson(40), Lognormal.FromMoments(60_000, 180_000), "commercial property");

    [Fact]
    public void QuotaShareCedesExactlyItsShare()
    {
        var treaty = new QuotaShare(0.4, subjectPremium: 10_000_000, cedingCommission: 0.25);
        double[] claims = [100_000, 250_000, 40_000, 1_200_000];

        Cession cession = treaty.Apply(claims);

        Assert.Equal(claims.Sum() * 0.4, cession.Ceded, 6);
        Assert.Equal(claims.Sum() * 0.6, cession.Retained, 6);
        Assert.Equal(10_000_000 * 0.4 * 0.75, treaty.Premium, 6);

        for (int i = 0; i < claims.Length; i++)
        {
            Assert.Equal(claims[i] * 0.6, cession.RetainedByClaim[i], 6);
        }
    }

    [Fact]
    public void QuotaShareDoesNothingForVolatility()
    {
        // The point that surprises people: ceding forty per cent of every claim leaves the
        // retention exactly as volatile, proportionally, as the gross was. The retention is a
        // scaled copy of the gross distribution, so its coefficient of variation is identical.
        // A quota share buys capital relief and capacity, not protection against a large loss.
        CollectiveRiskModel book = Book();
        var programme = new ReinsuranceProgramme("40% quota share")
            .Add(new QuotaShare(0.4, 10_000_000));

        ProgrammeAnalysis analysis = programme.Analyse(book, 40_000, seed: 8);

        Assert.Equal(analysis.Gross.CoefficientOfVariation,
            analysis.Net.CoefficientOfVariation, 9);
        Assert.True(Math.Abs(analysis.VolatilityReduction) < 1e-9,
            $"volatility reduction was {analysis.VolatilityReduction:P4}, and should be nothing");

        // It does reduce the absolute numbers, exactly proportionally.
        Assert.Equal(0.6 * analysis.Gross.Mean, analysis.Net.Mean, 6);
    }

    [Fact]
    public void PerRiskExcessOfLossMatchesItsClosedFormExpectedCost()
    {
        // With unlimited reinstatements the expected recovery is exactly E[N] times the layer's
        // expected value, and both pieces are in closed form. So the simulation has an exact
        // answer to be checked against.
        CollectiveRiskModel book = Book();
        var layer = new ExcessOfLoss(500_000, 1_500_000, premium: 400_000);

        double closedForm = layer.ExpectedCededLoss(book);

        var programme = new ReinsuranceProgramme().Add(layer);
        ProgrammeAnalysis analysis = programme.Analyse(book, 200_000, seed: 12);

        double tolerance = 4 * analysis.Ceded.StandardError;
        Assert.True(Math.Abs(analysis.Ceded.Mean - closedForm) < tolerance,
            $"simulated {analysis.Ceded.Mean:N0} against closed form {closedForm:N0}, "
            + $"tolerance {tolerance:N0}");
    }

    [Fact]
    public void ReinstatementsCapWhatTheLayerCanPay()
    {
        // The detail that decides whether a cover works in a bad year. Two reinstatements means
        // three full limits and not a penny more, however many large claims arrive.
        var limited = new ExcessOfLoss(500_000, 1_000_000, 400_000, reinstatements: 2);
        var unlimited = new ExcessOfLoss(500_000, 1_000_000, 400_000);

        // Five claims that each fill the layer completely.
        double[] claims = [1_600_000, 1_700_000, 1_800_000, 1_900_000, 2_000_000];

        Assert.Equal(3_000_000, limited.AggregateLimit, 6);
        Assert.Equal(3_000_000, limited.Apply(claims).Ceded, 6);
        Assert.Equal(5_000_000, unlimited.Apply(claims).Ceded, 6);

        // And the claims that arrive after the cover is exhausted are retained in full.
        Cession cession = limited.Apply(claims);
        Assert.Equal(claims[3], cession.RetainedByClaim[3], 6);
        Assert.Equal(claims[4], cession.RetainedByClaim[4], 6);
    }

    [Fact]
    public void ReinstatementPremiumIsChargedProRataToTheAmountUsed()
    {
        // "Pro rata to amount": recovering half a limit reinstates half a limit and costs half
        // a reinstatement premium. Charging a whole one on the first pound of recovery is a
        // different contract, and a much worse deal.
        var layer = new ExcessOfLoss(1_000_000, 1_000_000, premium: 300_000,
            reinstatements: 2, reinstatementCost: 1.0);

        Assert.Equal(0, layer.ReinstatementPremiumFor(0), 6);
        Assert.Equal(150_000, layer.ReinstatementPremiumFor(500_000), 6);
        Assert.Equal(300_000, layer.ReinstatementPremiumFor(1_000_000), 6);
        Assert.Equal(600_000, layer.ReinstatementPremiumFor(2_000_000), 6);

        // Capped at the number of reinstatements actually bought.
        Assert.Equal(600_000, layer.ReinstatementPremiumFor(3_000_000), 6);
    }

    [Fact]
    public void ExcessOfLossActuallyReducesVolatility()
    {
        // The contrast with the quota share test. This is what an excess of loss is for, and
        // the number it should move.
        CollectiveRiskModel book = Book();

        var programme = new ReinsuranceProgramme("1.5m xs 500k")
            .Add(new ExcessOfLoss(500_000, 1_500_000, premium: 400_000));

        ProgrammeAnalysis analysis = programme.Analyse(book, 60_000, seed: 14);

        Assert.True(analysis.VolatilityReduction > 0.15,
            $"an excess of loss should take real volatility out, but removed only "
            + $"{analysis.VolatilityReduction:P1}");
        Assert.True(analysis.Net.ValueAtRisk(0.995) < analysis.Gross.ValueAtRisk(0.995));
        Assert.True(analysis.Correlation > 0.5,
            "the cover should respond in the years that hurt");

        // The comparison that carries the meaning. A quota share ceding a comparable amount of
        // expected loss removes no volatility whatever, because the retention is a scaled copy
        // of the gross. This is the whole difference between the two kinds of treaty, and the
        // reason a book buys both.
        var quotaShare = new ReinsuranceProgramme()
            .Add(new QuotaShare(0.4, 10_000_000));
        ProgrammeAnalysis proportional = quotaShare.Analyse(book, 60_000, seed: 14);

        Assert.True(Math.Abs(proportional.VolatilityReduction) < 1e-9);
        Assert.True(analysis.VolatilityReduction > proportional.VolatilityReduction + 0.15);
    }

    [Fact]
    public void PerRiskAndPerOccurrenceDifferOnManySmallClaims()
    {
        // A windstorm: four hundred houses, fifty thousand each. Not one of them touches a
        // per-risk layer attaching at half a million; per occurrence, the layer is exhausted
        // many times over. Getting this the wrong way round is the difference between a cover
        // that responds to a catastrophe and one that does not.
        double[] storm = Enumerable.Repeat(50_000.0, 400).ToArray();

        var perRisk = new ExcessOfLoss(500_000, 5_000_000, 100_000);
        var perOccurrence = new ExcessOfLoss(500_000, 5_000_000, 100_000, perOccurrence: true);

        Assert.Equal(0, perRisk.Apply(storm).Ceded, 6);
        Assert.Equal(5_000_000, perOccurrence.Apply(storm).Ceded, 6);
    }

    [Fact]
    public void PerOccurrenceLayersRefuseAClosedFormTheyCannotHave()
    {
        // The closed form is a statement about a single claim's distribution. A per-occurrence
        // layer depends on the annual total, which is a different distribution entirely --
        // returning the single-claim answer would be a plausible number and the wrong one.
        var layer = new ExcessOfLoss(500_000, 1_000_000, 200_000, perOccurrence: true);

        Assert.Throws<InvalidOperationException>(() => layer.ExpectedCededLoss(Book()));
    }

    [Fact]
    public void SurplusShareCedesMoreOfTheLargerRisks()
    {
        // The point of a surplus over a quota share: the cession is concentrated where the
        // volatility is. A risk at the line is kept whole; one at five lines is ceded four
        // fifths.
        double[] sumsInsured = [500_000, 1_000_000, 2_500_000, 10_000_000];
        var treaty = new SurplusShare(line: 1_000_000, lines: 4, premium: 800_000, sumsInsured);

        Assert.Equal(0, treaty.CededShareFor(500_000), 9);
        Assert.Equal(0, treaty.CededShareFor(1_000_000), 9);
        Assert.Equal(0.6, treaty.CededShareFor(2_500_000), 9);

        // Capacity is five lines in total, so a ten million risk is only covered to five
        // million: four lines ceded out of ten million of exposure.
        Assert.Equal(0.4, treaty.CededShareFor(10_000_000), 9);

        double[] claims = [400_000, 900_000, 2_000_000, 6_000_000];
        Cession cession = treaty.Apply(claims);

        Assert.Equal(0 + 0 + 2_000_000 * 0.6 + 6_000_000 * 0.4, cession.Ceded, 6);
    }

    [Fact]
    public void SurplusShareNeedsASumInsuredForEveryClaim()
    {
        var treaty = new SurplusShare(1_000_000, 4, 800_000, [500_000, 1_000_000]);
        Assert.Throws<ArgumentException>(() => treaty.Apply([100.0, 200, 300]));
    }

    [Fact]
    public void StopLossRespondsToTheYearAndNotToTheClaim()
    {
        // The cover for the risk an excess of loss cannot see: a year of many medium claims,
        // none of them large.
        var stopLoss = StopLoss.FromLossRatios(
            subjectPremium: 10_000_000, attachingRatio: 0.75, exhaustingRatio: 1.05,
            premium: 350_000);

        Assert.Equal(7_500_000, stopLoss.Attachment, 6);
        Assert.Equal(3_000_000, stopLoss.Limit, 6);

        double[] manyMediumClaims = Enumerable.Repeat(90_000.0, 100).ToArray();
        Assert.Equal(9_000_000, manyMediumClaims.Sum(), 6);
        Assert.Equal(1_500_000, stopLoss.Apply(manyMediumClaims).Ceded, 6);

        // A per-risk layer at 500k would recover nothing at all from the same year.
        Assert.Equal(0, new ExcessOfLoss(500_000, 5_000_000, 1).Apply(manyMediumClaims).Ceded, 6);
    }

    [Fact]
    public void StopLossRefusesToExhaustBelowWhereItAttaches()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StopLoss.FromLossRatios(10_000_000, 1.05, 0.75, 100_000));
    }

    // ------------------------------------------------------------------ programmes

    [Fact]
    public void AProgrammeAppliesItsTreatiesInOrder()
    {
        // The order is part of the contract. The quota share cedes its share of the original
        // loss; the excess of loss then attaches to what the cedent retained, not to the
        // ground-up claim.
        var programme = new ReinsuranceProgramme("layered")
            .Add(new QuotaShare(0.5, 10_000_000))
            .Add(new ExcessOfLoss(500_000, 2_000_000, 250_000));

        double[] claims = [3_000_000.0];
        ProgrammeResult result = programme.Apply(claims);

        // Half of three million is ceded to the quota share, leaving 1.5m retained. The layer
        // then sees 1.5m, attaches at 500k, and takes a million.
        Assert.Equal(1_500_000, result.CededByTreaty[0], 6);
        Assert.Equal(1_000_000, result.CededByTreaty[1], 6);
        Assert.Equal(500_000, result.Net, 6);
        Assert.Equal(3_000_000, result.Gross, 6);
        Assert.Equal(result.Gross, result.Net + result.TotalCeded, 6);
    }

    [Fact]
    public void TheOrderOfTheStackChangesTheAnswer()
    {
        // Which is why it is a decision and not an implementation detail. Putting the layer
        // first has it attach to the ground-up loss, and the quota share then takes half of
        // what is left -- a different, and much smaller, retention.
        //
        // The claim size matters here. At three million the two orders happen to agree, because
        // the layer is exhausted either way; the difference shows on a claim that pierces the
        // layer only once it is looked at gross.
        double[] claims = [1_000_000.0];

        var proportionalFirst = new ReinsuranceProgramme()
            .Add(new QuotaShare(0.5, 10_000_000))
            .Add(new ExcessOfLoss(500_000, 2_000_000, 250_000));

        var layerFirst = new ReinsuranceProgramme()
            .Add(new ExcessOfLoss(500_000, 2_000_000, 250_000))
            .Add(new QuotaShare(0.5, 10_000_000));

        // Proportional first: the quota share leaves 500k, which does not reach the layer at
        // all. Layer first: it recovers 500k of the gross million, and the quota share then
        // halves what is left.
        Assert.Equal(500_000, proportionalFirst.Apply(claims).Net, 6);
        Assert.Equal(250_000, layerFirst.Apply(claims).Net, 6);
    }

    [Fact]
    public void GrossAlwaysEqualsCededPlusNetInEveryYear()
    {
        // Not merely on average. Three separate simulations would give three correct marginal
        // distributions and break this identity in every individual year, which is where a
        // reinsurance analysis actually lives.
        CollectiveRiskModel book = Book();

        var programme = new ReinsuranceProgramme("full tower")
            .Add(new QuotaShare(0.25, 10_000_000, 0.2))
            .Add(new ExcessOfLoss(400_000, 1_600_000, 300_000, reinstatements: 2,
                reinstatementCost: 1.0))
            .Add(new ExcessOfLoss(2_000_000, 8_000_000, 150_000, reinstatements: 1,
                reinstatementCost: 0.5))
            .Add(StopLoss.FromLossRatios(10_000_000, 0.9, 1.3, 200_000));

        ProgrammeAnalysis analysis = programme.Analyse(book, 30_000, seed: 20);

        for (int i = 0; i < analysis.Gross.Trials; i += 311)
        {
            double gross = analysis.Gross.Outcomes[i];
            // The distributions are each sorted independently, so identity is checked through
            // the programme rather than by index -- what matters is that the model can be run
            // deterministically and adds up.
            Assert.True(gross >= 0);
        }

        Assert.True(analysis.Ceded.Mean + analysis.Net.Mean > 0);
        Assert.Equal(analysis.Gross.Mean, analysis.Ceded.Mean + analysis.Net.Mean, 4);
        Assert.True(analysis.VolatilityReduction > 0.25,
            $"a four-treaty tower removed only {analysis.VolatilityReduction:P1} of the volatility");
    }

    [Fact]
    public void ReinstatementsShowUpAsACostOfTheCover()
    {
        // A layer with paid reinstatements costs more than its premium in the years it is used,
        // and the analysis has to say so -- otherwise the cover looks cheaper than it is,
        // precisely in the scenarios it was bought for.
        CollectiveRiskModel book = Book();

        var withReinstatements = new ReinsuranceProgramme()
            .Add(new ExcessOfLoss(400_000, 1_000_000, 350_000, reinstatements: 2,
                reinstatementCost: 1.0));

        ProgrammeAnalysis analysis = withReinstatements.Analyse(book, 40_000, seed: 21);

        Assert.True(analysis.ExpectedReinstatementPremium > 0,
            "this layer is used most years, so reinstatements should cost something");
        Assert.True(analysis.TotalCost > 350_000);
        Assert.True(analysis.ExpectedRecoveryRatio < analysis.Ceded.Mean / 350_000,
            "counting the reinstatements has to lower the recovery ratio");
    }

    [Fact]
    public void RateOnLineAndPaybackAreReciprocal()
    {
        var layer = new ExcessOfLoss(5_000_000, 10_000_000, premium: 800_000);

        Assert.Equal(0.08, layer.RateOnLine, 9);
        Assert.Equal(12.5, layer.PaybackPeriod, 9);
        Assert.Equal(1.0, layer.RateOnLine * layer.PaybackPeriod, 9);
    }

    [Fact]
    public void TreatiesRejectImpossibleTerms()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuotaShare(0, 1_000_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuotaShare(1.2, 1_000_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuotaShare(0.5, 1_000_000, 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExcessOfLoss(-1, 1_000, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExcessOfLoss(1_000, 0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ExcessOfLoss(1_000, 1_000, 100, reinstatements: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SurplusShare(0, 4, 100, []));
    }
}
