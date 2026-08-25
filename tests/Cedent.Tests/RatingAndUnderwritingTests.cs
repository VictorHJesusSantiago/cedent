using Cedent.Rating;
using Cedent.Underwriting;
using Xunit;

namespace Cedent.Tests;

public class RatingTests
{
    private static RatingEngine MotorPlan()
    {
        var plan = new RatingEngine("private motor", baseRate: 320);

        plan.Add(RatingFactor.Banded("driver age", "age",
        [
            (21, 2.40),
            (25, 1.65),
            (35, 1.00),      // the base level
            (60, 0.88),
            (75, 1.05),
            (double.MaxValue, 1.45),
        ]));

        plan.Add(RatingFactor.Categorical("vehicle group", "group", new Dictionary<string, double>
        {
            ["1-5"] = 0.72,
            ["6-10"] = 0.90,
            ["11-20"] = 1.00,
            ["21-30"] = 1.38,
            ["31-50"] = 2.10,
        }));

        plan.Add(RatingFactor.Categorical("no claims discount", "ncd",
            new Dictionary<string, double>
            {
                ["0"] = 1.00,
                ["1"] = 0.85,
                ["2"] = 0.75,
                ["3"] = 0.68,
                ["4"] = 0.62,
                ["5+"] = 0.55,
            }));

        plan.Commission = 0.15;
        plan.VariableExpense = 0.12;
        plan.ProfitLoading = 0.05;
        plan.FixedExpense = 18;
        return plan;
    }

    private static RiskProfile Driver(int age, string group, string ncd)
        => new RiskProfile($"driver {age} / {group} / ncd {ncd}")
            .With("age", age).With("group", group).With("ncd", ncd);

    [Fact]
    public void ABaseRiskPaysTheBaseRate()
    {
        // The convention that makes a multiplicative plan readable: a risk at every factor's
        // base level has a risk premium equal to the base rate exactly.
        RatingEngine plan = MotorPlan();
        Quote quote = plan.Rate(Driver(30, "11-20", "0"));

        Assert.Equal(320, quote.RiskPremium, 9);
    }

    [Fact]
    public void RelativitiesMultiply()
    {
        RatingEngine plan = MotorPlan();
        Quote quote = plan.Rate(Driver(23, "21-30", "3"));

        Assert.Equal(320 * 1.65 * 1.38 * 0.68, quote.RiskPremium, 6);
    }

    [Fact]
    public void LoadingDividesRatherThanMultiplies()
    {
        // The trap. Expenses and commission are proportions of the office premium, not of the
        // risk premium -- a broker takes fifteen per cent of what the customer pays. So the
        // office premium is the risk premium divided by what is left, not multiplied by one
        // plus the loading.
        RatingEngine plan = MotorPlan();
        Quote quote = plan.Rate(Driver(30, "11-20", "0"));

        double loadings = 0.15 + 0.12 + 0.05;
        double expected = (320 + 18) / (1 - loadings);

        Assert.Equal(expected, quote.OfficePremium, 6);

        // And the difference from doing it the wrong way, which is not small: at a combined
        // loading of 32% the multiplicative version undercharges by nearly a third of the
        // loading itself.
        double wrong = (320 + 18) * (1 + loadings);
        Assert.True(quote.OfficePremium > wrong,
            $"correct {quote.OfficePremium:N2}, the multiplicative mistake {wrong:N2}");
        Assert.True((quote.OfficePremium - wrong) / quote.OfficePremium > 0.08);
    }

    [Fact]
    public void TheCommissionAndExpenseComeOutOfTheOfficePremiumExactly()
    {
        // The identity the division is there to satisfy: charge the office premium, pay the
        // commission, the expenses and the profit out of it, and exactly the risk premium plus
        // the fixed expense is left.
        RatingEngine plan = MotorPlan();
        Quote quote = plan.Rate(Driver(45, "6-10", "5+"));

        double takenOut = quote.OfficePremium * (plan.Commission + plan.VariableExpense
            + plan.ProfitLoading);
        double left = quote.OfficePremium - takenOut - plan.FixedExpense;

        Assert.Equal(quote.RiskPremium, left, 6);
    }

    [Fact]
    public void TheQuoteExplainsItself()
    {
        // A regulator can ask for the derivation of any premium charged, and a broker certainly
        // will. A rating engine that returns a single number is unusable in both conversations.
        RatingEngine plan = MotorPlan();
        Quote quote = plan.Rate(Driver(19, "31-50", "0"));

        Assert.Contains(quote.Steps, s => s.Description.Contains("base rate"));
        Assert.Contains(quote.Steps, s => s.Description.Contains("driver age"));
        Assert.Contains(quote.Steps, s => s.Description.Contains("vehicle group"));
        Assert.Contains(quote.Steps, s => s.Description.Contains("commission"));

        // Every step's running total is the previous one times its factor, so the trail
        // actually reconstructs the premium rather than narrating it.
        for (int i = 1; i < quote.Steps.Count; i++)
        {
            if (double.IsNaN(quote.Steps[i].Factor))
            {
                continue;
            }
            Assert.Equal(quote.Steps[i - 1].RunningTotal * quote.Steps[i].Factor,
                quote.Steps[i].RunningTotal, 6);
        }

        string explanation = quote.Explain();
        Assert.Contains("2.400", explanation);
        Assert.Contains("expected loss ratio", explanation);
    }

    [Fact]
    public void AnUnknownLevelIsAnErrorAndNotAnAverage()
    {
        // Defaulting to a relativity of one would rate an unrecognised vehicle group as if it
        // were an average one -- which is exactly the wrong guess, because the groups nobody
        // has coded for are usually the unusual ones.
        RatingEngine plan = MotorPlan();
        RiskProfile exotic = Driver(40, "51-70", "2");

        var exception = Assert.Throws<KeyNotFoundException>(() => plan.Rate(exotic));
        Assert.Contains("51-70", exception.Message);
        Assert.Contains("31-50", exception.Message);
    }

    [Fact]
    public void AMissingAttributeIsAnErrorTooAndSaysWhatIsThere()
    {
        RatingEngine plan = MotorPlan();
        var incomplete = new RiskProfile("no ncd").With("age", 30).With("group", "11-20");

        var exception = Assert.Throws<KeyNotFoundException>(() => plan.Rate(incomplete));
        Assert.Contains("ncd", exception.Message);
        Assert.Contains("age", exception.Message);
    }

    [Fact]
    public void BandsMustBeInOrder()
    {
        // Out-of-order bands mean the first matching band is not the right one, and every risk
        // above the fold is misrated -- silently, and only for some of the book.
        var exception = Assert.Throws<ArgumentException>(() =>
            RatingFactor.Banded("broken", "age", [(30, 1.0), (25, 1.2), (double.MaxValue, 1.5)]));

        Assert.Contains("increasing order", exception.Message);
    }

    [Fact]
    public void ANonPositiveRelativityIsRefused()
    {
        Assert.Throws<ArgumentException>(() => RatingFactor.Categorical("free", "kind",
            new Dictionary<string, double> { ["a"] = 1.0, ["b"] = 0.0 }));
    }

    [Fact]
    public void LoadingsThatLeaveNothingForClaimsAreRefused()
    {
        var plan = new RatingEngine("impossible", 100)
        {
            Commission = 0.5,
            VariableExpense = 0.4,
            ProfitLoading = 0.2,
        };
        var exception = Assert.Throws<InvalidOperationException>(
            () => plan.Rate(new RiskProfile("anyone")));

        Assert.Contains("nothing for claims", exception.Message);
    }

    [Fact]
    public void AMinimumPremiumIsAFloorAndNotAFactor()
    {
        RatingEngine plan = MotorPlan();
        plan.MinimumPremium = 400;

        Quote cheap = plan.Rate(Driver(50, "1-5", "5+"));
        Quote expensive = plan.Rate(Driver(19, "31-50", "0"));

        Assert.Equal(400, cheap.OfficePremium, 6);
        Assert.True(expensive.OfficePremium > 400);
        Assert.Contains(cheap.Steps, s => s.Description.Contains("minimum"));
        Assert.DoesNotContain(expensive.Steps, s => s.Description.Contains("minimum"));
    }

    [Fact]
    public void ExposureScalesTheRiskPremiumButNotTheFixedExpense()
    {
        // Twice the exposure is twice the expected claims and the same one policy to administer.
        RatingEngine plan = MotorPlan();

        Quote single = plan.Rate(Driver(30, "11-20", "0"));
        Quote doubled = plan.Rate(Driver(30, "11-20", "0"), exposure: 2);

        Assert.Equal(2 * single.RiskPremium, doubled.RiskPremium, 6);
        Assert.True(doubled.OfficePremium < 2 * single.OfficePremium,
            "the fixed expense should not double along with the exposure");
    }
}

public class CredibilityTests
{
    [Fact]
    public void TheTraditionalFullCredibilityStandardIsAboutElevenHundredClaims()
    {
        // 90% confidence within 5% gives 1,082 claims, which is the number in every textbook
        // and on every credibility table an actuary has ever used.
        double standard = Credibility.FullCredibilityStandard(0.05, 0.90);
        Assert.Equal(1082, standard, 0);
    }

    [Fact]
    public void SeverityVariationRaisesTheStandardSubstantially()
    {
        // Frequency alone is the easy case. Once claim sizes vary too, far more claims are
        // needed -- which is why full credibility on a liability account is rare.
        double frequencyOnly = Credibility.FullCredibilityStandard(0.05, 0.90);
        double withSeverity = Credibility.FullCredibilityStandard(0.05, 0.90,
            severityCoefficientOfVariation: 2.0);

        Assert.Equal(frequencyOnly * 5, withSeverity, 6);
    }

    [Fact]
    public void LimitedFluctuationCredibilityRisesWithTheSquareRoot()
    {
        double standard = 1082;

        Assert.Equal(0, Credibility.LimitedFluctuation(0, standard), 9);
        Assert.Equal(0.5, Credibility.LimitedFluctuation(standard / 4, standard), 9);
        Assert.Equal(1, Credibility.LimitedFluctuation(standard, standard), 9);
        Assert.Equal(1, Credibility.LimitedFluctuation(5 * standard, standard), 9);
    }

    [Fact]
    public void BuhlmannGivesNoCredibilityWhenTheRisksAreIndistinguishable()
    {
        // The answer limited fluctuation cannot reach. If every risk in the book is genuinely
        // the same, an individual risk's experience says nothing about that risk -- however
        // many claims it has -- because there is nothing to distinguish.
        Assert.Equal(0, Credibility.BuhlmannStraub(10_000, expectedProcessVariance: 500,
            varianceOfHypotheticalMeans: 0), 9);
    }

    [Fact]
    public void BuhlmannCredibilityRisesWithExposureAndWithHeterogeneity()
    {
        double small = Credibility.BuhlmannStraub(10, 100, 5);
        double large = Credibility.BuhlmannStraub(1000, 100, 5);
        Assert.True(large > small);

        double homogeneous = Credibility.BuhlmannStraub(100, 100, 1);
        double heterogeneous = Credibility.BuhlmannStraub(100, 100, 50);
        Assert.True(heterogeneous > homogeneous,
            "a book of widely differing risks makes each risk's own experience more informative");

        // Z = n / (n + k), so at n equal to k the credibility is exactly one half.
        Assert.Equal(0.5, Credibility.BuhlmannStraub(20, 100, 5), 9);
    }

    [Fact]
    public void TheVarianceComponentsAreRecoveredFromABook()
    {
        // A book built so the answer is known: five risks with genuinely different means and a
        // common within-risk spread.
        var random = new Random(11);
        var observations = new List<IReadOnlyList<double>>();
        double[] trueMeans = [80, 100, 120, 140, 160];

        foreach (double mean in trueMeans)
        {
            var series = new List<double>();
            for (int year = 0; year < 40; year++)
            {
                // Box-Muller from a plain Random, deliberately: the estimator under test must
                // not share a generator with the data it is estimating from.
                double u1 = random.NextDouble();
                double u2 = random.NextDouble();
                double z = Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
                series.Add(mean + 30 * z);
            }
            observations.Add(series);
        }

        (double processVariance, double hypotheticalVariance) =
            Credibility.EstimateComponents(observations);

        Assert.True(Math.Abs(processVariance - 900) < 250,
            $"process variance came back as {processVariance:N0}, expected about 900");

        double actualSpread = trueMeans.Sum(m => (m - trueMeans.Average()) * (m - trueMeans.Average()))
            / (trueMeans.Length - 1);
        Assert.True(Math.Abs(hypotheticalVariance - actualSpread) < actualSpread,
            $"between-risk variance came back as {hypotheticalVariance:N0}, "
            + $"expected about {actualSpread:N0}");
    }

    [Fact]
    public void ANegativeBetweenRiskVarianceIsReportedRatherThanHidden()
    {
        // It means the differences between risks are no larger than luck would produce. Turning
        // it quietly positive would manufacture credibility out of noise; the honest response is
        // a weight of zero, and the caller can see why.
        var identical = new List<IReadOnlyList<double>>
        {
            new double[] { 100, 100, 100, 100 },
            new double[] { 100, 100, 100, 100 },
            new double[] { 100, 100, 100, 100 },
        };

        (double process, double hypothetical) = Credibility.EstimateComponents(identical);
        Assert.Equal(0, process, 9);
        Assert.Equal(0, hypothetical, 9);
        Assert.Equal(0, Credibility.BuhlmannStraub(1000, process, hypothetical), 9);
    }

    [Fact]
    public void BlendingIsAWeightedAverage()
    {
        Assert.Equal(100, Credibility.Blend(0, 500, 100), 9);
        Assert.Equal(500, Credibility.Blend(1, 500, 100), 9);
        Assert.Equal(300, Credibility.Blend(0.5, 500, 100), 9);

        Assert.Throws<ArgumentOutOfRangeException>(() => Credibility.Blend(1.5, 500, 100));
    }
}

public class UnderwritingTests
{
    private static UnderwritingEngine Rules() => new UnderwritingEngine("commercial property")
        .Add(
            Rule.DeclineIf("excluded trade",
                r => r.Text("trade") is "fireworks" or "waste recycling",
                "the trade is on the excluded list"),

            Rule.DeclineIf("no flood defences",
                r => r.Text("floodZone") == "3" && !bool.Parse(r.Text("floodDefences")),
                "zone 3 flood exposure with no defences"),

            Rule.ReferIf("claims history",
                r => r.Number("claimsInThreeYears") >= 3,
                "three or more claims in three years"),

            Rule.WithinAuthority("sum insured authority", "sumInsured", 5_000_000),

            Rule.LoadIf("old wiring", r => r.Number("wiringAge") > 25, 1.25,
                "electrical installation over 25 years old"),

            Rule.LoadIf("no sprinklers", r => !bool.Parse(r.Text("sprinklers")), 1.15,
                "no automatic sprinkler protection"));

    private static RiskProfile Risk(string reference, string trade = "office",
        string floodZone = "1", bool floodDefences = true, int claims = 0,
        double sumInsured = 1_000_000, int wiringAge = 5, bool sprinklers = true)
        => new RiskProfile(reference)
            .With("trade", trade)
            .With("floodZone", floodZone)
            .With("floodDefences", floodDefences)
            .With("claimsInThreeYears", claims)
            .With("sumInsured", sumInsured)
            .With("wiringAge", wiringAge)
            .With("sprinklers", sprinklers);

    [Fact]
    public void ACleanRiskIsAccepted()
    {
        UnderwritingDecision decision = Rules().Evaluate(Risk("clean"));

        Assert.Equal(Verdict.Accept, decision.Verdict);
        Assert.True(decision.IsAccepted);
        Assert.Equal(1.0, decision.TotalLoading, 9);
        Assert.Empty(decision.Findings);
    }

    [Fact]
    public void TheStrictestVerdictWins()
    {
        // Arbitration by severity keeps the rules independent of each other: no rule needs to
        // know what the others concluded, and adding one can only ever make the answer stricter.
        UnderwritingDecision decision = Rules().Evaluate(
            Risk("bad", trade: "fireworks", claims: 4, wiringAge: 40));

        Assert.Equal(Verdict.Decline, decision.Verdict);
        Assert.True(decision.IsDeclined);
    }

    [Fact]
    public void EveryRuleRunsEvenAfterOneDeclines()
    {
        // The point of a rule engine rather than a chain of if statements. Stopping at the first
        // decline produces a decision that says "excluded trade" when the risk was also outside
        // authority and had four claims -- so the broker fixes one thing, resubmits, and is
        // declined again for the next reason down.
        UnderwritingDecision decision = Rules().Evaluate(
            Risk("everything wrong", trade: "waste recycling", floodZone: "3",
                floodDefences: false, claims: 5, sumInsured: 8_000_000, wiringAge: 45,
                sprinklers: false));

        Assert.Equal(Verdict.Decline, decision.Verdict);
        Assert.Equal(6, decision.Findings.Count());
        Assert.Equal(2, decision.DeclineReasons.Count());

        string explanation = decision.Explain();
        Assert.Contains("excluded list", explanation);
        Assert.Contains("flood", explanation);
        Assert.Contains("authority", explanation);
        Assert.Contains("sprinkler", explanation);
    }

    [Fact]
    public void LoadingsCompound()
    {
        UnderwritingDecision decision = Rules().Evaluate(
            Risk("tired building", wiringAge: 40, sprinklers: false));

        Assert.Equal(Verdict.Load, decision.Verdict);
        Assert.True(decision.IsAccepted);
        Assert.Equal(1.25 * 1.15, decision.TotalLoading, 9);
    }

    [Fact]
    public void ADeclinedRiskCarriesNoLoading()
    {
        // There is no premium to load, and a loading on a declined risk would be a number that
        // invites someone to quote it.
        UnderwritingDecision decision = Rules().Evaluate(
            Risk("declined", trade: "fireworks", wiringAge: 40, sprinklers: false));

        Assert.Equal(Verdict.Decline, decision.Verdict);
        Assert.Equal(1.0, decision.TotalLoading, 9);
    }

    [Fact]
    public void ARiskOutsideAuthorityIsReferredAndStillQuoted()
    {
        UnderwritingDecision decision = Rules().Evaluate(
            Risk("large", sumInsured: 7_500_000));

        Assert.Equal(Verdict.Refer, decision.Verdict);
        Assert.True(decision.NeedsReferral);
        Assert.False(decision.IsDeclined);
        Assert.Contains("7,500,000", decision.Explain());
    }

    [Fact]
    public void MissingDataIsAReferralAndNotAnAcceptance()
    {
        // A rule that cannot see the data it needs has not accepted the risk -- it has failed
        // to consider it. Treating that as acceptance is how a risk gets written because a
        // field was blank.
        var incomplete = new RiskProfile("blank form").With("trade", "office");
        UnderwritingDecision decision = Rules().Evaluate(incomplete);

        Assert.Equal(Verdict.Refer, decision.Verdict);
        Assert.Contains(decision.Findings, f => f.Reason.Contains("could not be evaluated"));
    }

    [Fact]
    public void UnderwritingAndRatingCombine()
    {
        var rating = new RatingEngine("commercial property", baseRate: 2_500)
        {
            Commission = 0.20,
            VariableExpense = 0.10,
            ProfitLoading = 0.05,
        };

        UnderwritingEngine underwriting = Rules();

        (UnderwritingDecision loaded, Quote? loadedQuote) =
            underwriting.Consider(Risk("tired", wiringAge: 40, sprinklers: false), rating);
        (UnderwritingDecision clean, Quote? cleanQuote) =
            underwriting.Consider(Risk("clean"), rating);
        (UnderwritingDecision declined, Quote? noQuote) =
            underwriting.Consider(Risk("no", trade: "fireworks"), rating);

        Assert.NotNull(cleanQuote);
        Assert.NotNull(loadedQuote);
        Assert.Null(noQuote);

        Assert.Equal(Verdict.Decline, declined.Verdict);
        Assert.Equal(loaded.TotalLoading * cleanQuote!.RiskPremium, loadedQuote!.RiskPremium, 6);
    }

    [Fact]
    public void ABookOfSubmissionsIsSummarisedByWhichRulesFire()
    {
        // The most useful report a rule engine produces. A rule firing on most submissions is a
        // pricing signal written in the wrong place; a rule that never fires is dead or wrong.
        var submissions = new List<RiskProfile>();
        var random = new Random(5);

        for (int i = 0; i < 500; i++)
        {
            submissions.Add(Risk($"sub {i}",
                trade: random.NextDouble() < 0.05 ? "fireworks" : "office",
                claims: random.NextDouble() < 0.15 ? 4 : 0,
                sumInsured: random.NextDouble() < 0.10 ? 7_000_000 : 1_000_000,
                wiringAge: random.NextDouble() < 0.30 ? 40 : 5,
                sprinklers: random.NextDouble() >= 0.25));
        }

        PortfolioDecisions decisions = Rules().EvaluateAll(submissions);

        Assert.Equal(500, decisions.Total);
        Assert.Equal(500, decisions.Accepted + decisions.Loaded + decisions.Referred
            + decisions.Declined);
        Assert.True(decisions.Declined > 0);
        Assert.True(decisions.Referred > 0);

        var activity = decisions.RuleActivity().ToList();
        Assert.NotEmpty(activity);

        // Ordered by how often each fired, most first.
        for (int i = 1; i < activity.Count; i++)
        {
            Assert.True(activity[i - 1].Count >= activity[i].Count);
        }

        // The rule nobody triggered does not appear at all, which is how a dead rule is spotted.
        Assert.DoesNotContain(activity, a => a.Rule == "no flood defences");
        Assert.Contains("500", decisions.Report());
    }
}
