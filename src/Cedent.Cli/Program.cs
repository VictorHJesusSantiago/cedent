using Cedent.Distributions;
using Cedent.Rating;
using Cedent.Reinsurance;
using Cedent.Reserving;
using Cedent.Risk;
using Cedent.Simulation;
using Cedent.Underwriting;

namespace Cedent.Cli;

/// <summary>
/// A worked example of the whole engine, on one book of business.
/// </summary>
/// <remarks>
/// Every section prints numbers that can be checked: closed forms beside simulated ones,
/// published reserving figures beside computed ones, and standard errors beside every estimate
/// that has one.
/// </remarks>
public static class Program
{
    public static int Main(string[] args)
    {
        string command = args.Length > 0 ? args[0].ToLowerInvariant() : "demo";

        switch (command)
        {
            case "rate":
                Rate();
                break;
            case "underwrite":
                Underwrite();
                break;
            case "simulate":
                Simulate();
                break;
            case "reinsure":
                Reinsure();
                break;
            case "reserve":
                Reserve();
                break;
            case "demo":
                Rate();
                Underwrite();
                Simulate();
                Reinsure();
                Reserve();
                break;
            case "help":
            case "--help":
                Usage();
                break;
            default:
                Console.Error.WriteLine($"unknown command '{command}'");
                Usage();
                return 1;
        }
        return 0;
    }

    private static void Usage() => Console.WriteLine("""
        cedent -- an actuarial engine for insurance and underwriting

        usage: cedent <command>

          rate         build a rating plan and quote a few risks
          underwrite   run submissions through the underwriting rules
          simulate     aggregate losses, by Monte Carlo and by Panjer recursion
          reinsure     price and analyse a reinsurance programme
          reserve      chain ladder, Mack, Bornhuetter-Ferguson and Cape Cod
          demo         all of the above, in order
        """);

    private static void Heading(string title)
    {
        Console.WriteLine();
        Console.WriteLine(new string('=', 78));
        Console.WriteLine(title);
        Console.WriteLine(new string('=', 78));
        Console.WriteLine();
    }

    // ------------------------------------------------------------------ rating

    private static RatingEngine MotorPlan()
    {
        var plan = new RatingEngine("private motor", baseRate: 320);

        plan.Add(RatingFactor.Banded("driver age", "age",
        [
            (21, 2.40), (25, 1.65), (35, 1.00), (60, 0.88), (75, 1.05), (double.MaxValue, 1.45),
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
        plan.MinimumPremium = 180;
        return plan;
    }

    private static void Rate()
    {
        Heading("1. rating engine");

        RatingEngine plan = MotorPlan();
        Console.WriteLine(plan.Describe());

        (string name, int age, string group, string ncd)[] drivers =
        [
            ("a base risk", 30, "11-20", "0"),
            ("young driver, fast car", 19, "31-50", "0"),
            ("experienced, small car", 52, "1-5", "5+"),
            ("returning after a claim", 41, "21-30", "0"),
        ];

        foreach ((string name, int age, string group, string ncd) in drivers)
        {
            var risk = new RiskProfile(name)
                .With("age", age).With("group", group).With("ncd", ncd);
            Console.WriteLine(plan.Rate(risk).Explain());
        }

        Console.WriteLine("the loading is a division, not a multiplication: expenses and");
        Console.WriteLine("commission come out of the office premium, so the base risk pays");
        double loadings = plan.Commission + plan.VariableExpense + plan.ProfitLoading;
        Console.WriteLine($"  (320 + 18) / (1 - {loadings:F2}) = "
            + $"{(320 + 18) / (1 - loadings):N2}");
        Console.WriteLine($"and not (320 + 18) x (1 + {loadings:F2}) = "
            + $"{(320 + 18) * (1 + loadings):N2}, which would undercharge by "
            + $"{((320 + 18) / (1 - loadings) - (320 + 18) * (1 + loadings)):N2}.");

        // Credibility, on the same page, because it is what turns a book rate into a rate for
        // one large risk.
        Console.WriteLine();
        double standard = Credibility.FullCredibilityStandard(0.05, 0.90);
        Console.WriteLine($"full credibility at 90% within 5%: {standard:N0} claims");

        foreach (int claims in new[] { 10, 100, 500, 1082 })
        {
            double z = Credibility.LimitedFluctuation(claims, standard);
            Console.WriteLine($"  {claims,5} claims -> credibility {z:P1}, "
                + $"a fleet running at 400 against a book rate of 320 is charged "
                + $"{Credibility.Blend(z, 400, 320):N0}");
        }
    }

    // ------------------------------------------------------------------ underwriting

    private static void Underwrite()
    {
        Heading("2. underwriting rules");

        var rules = new UnderwritingEngine("commercial property").Add(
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

        RiskProfile Build(string reference, string trade, string zone, bool defences,
            int claims, double sumInsured, int wiring, bool sprinklers)
            => new RiskProfile(reference)
                .With("trade", trade).With("floodZone", zone).With("floodDefences", defences)
                .With("claimsInThreeYears", claims).With("sumInsured", sumInsured)
                .With("wiringAge", wiring).With("sprinklers", sprinklers);

        RiskProfile[] submissions =
        [
            Build("a clean office", "office", "1", true, 0, 1_200_000, 6, true),
            Build("a tired warehouse", "warehouse", "1", true, 0, 2_400_000, 41, false),
            Build("a large factory", "manufacturing", "2", true, 1, 7_500_000, 12, true),
            Build("everything at once", "waste recycling", "3", false, 5, 8_000_000, 45, false),
        ];

        foreach (RiskProfile submission in submissions)
        {
            Console.WriteLine(rules.Evaluate(submission).Explain());
        }

        Console.WriteLine("every rule runs on every risk, even after one has declined it.");
        Console.WriteLine("stopping at the first decline would send the broker back four times.");
        Console.WriteLine();

        // A book, to show the rule activity report.
        var random = new Random(5);
        var book = new List<RiskProfile>();
        for (int i = 0; i < 2_000; i++)
        {
            book.Add(Build($"submission {i}",
                random.NextDouble() < 0.04 ? "fireworks" : "office",
                random.NextDouble() < 0.08 ? "3" : "1",
                random.NextDouble() >= 0.4,
                random.NextDouble() < 0.15 ? 4 : 0,
                random.NextDouble() < 0.10 ? 7_000_000 : 1_000_000,
                random.NextDouble() < 0.30 ? 40 : 5,
                random.NextDouble() >= 0.25));
        }
        Console.WriteLine(rules.EvaluateAll(book).Report());
    }

    // ------------------------------------------------------------------ simulation

    private static CollectiveRiskModel Book() => new(
        NegativeBinomial.FromMeanAndDispersion(mean: 45, dispersionRatio: 1.6),
        Lognormal.FromMoments(mean: 60_000, standardDeviation: 180_000),
        "commercial property, 45 claims a year");

    private static void Simulate()
    {
        Heading("3. aggregate loss");

        CollectiveRiskModel book = Book();
        Console.WriteLine(book.Summary());
        Console.WriteLine();

        Console.WriteLine("the variance has two terms, and the second is the one that gets left");
        Console.WriteLine("out: Var[S] = E[N] Var[X] + Var[N] E[X]^2. Dropping it here would");
        double dropped = Math.Sqrt(book.Frequency.Mean * book.Severity.Variance);
        Console.WriteLine($"report a standard deviation of {dropped:N0} instead of "
            + $"{book.StandardDeviationOfLoss:N0}.");
        Console.WriteLine();

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        LossDistribution simulated = new MonteCarloEngine(500_000, seed: 20240117).Run(book);
        stopwatch.Stop();

        Console.WriteLine(simulated.Summary("simulated aggregate loss"));
        Console.WriteLine($"  {simulated.Trials:N0} years in {stopwatch.Elapsed.TotalSeconds:F2} s");
        Console.WriteLine();

        // The exact answer, for comparison.
        stopwatch.Restart();
        AggregateLattice exact = PanjerRecursion.Compute(book.Frequency, book.Severity, 25_000);
        stopwatch.Stop();

        Console.WriteLine("the same distribution computed exactly, by Panjer's recursion,");
        Console.WriteLine($"on a lattice of 25,000 in {stopwatch.Elapsed.TotalSeconds:F2} s:");
        Console.WriteLine();
        Console.WriteLine($"{"",-18}{"simulated",16}{"exact",16}{"difference",14}");
        Report("mean", simulated.Mean, exact.Mean);
        Report("standard dev.", simulated.StandardDeviation, exact.StandardDeviation);
        Report("median", simulated.Quantile(0.5), exact.ValueAtRisk(0.5));
        Report("95th percentile", simulated.ValueAtRisk(0.95), exact.ValueAtRisk(0.95));
        Report("99th percentile", simulated.ValueAtRisk(0.99), exact.ValueAtRisk(0.99));
        Report("99.5th (VaR)", simulated.ValueAtRisk(0.995), exact.ValueAtRisk(0.995));
        Report("99.5th (TVaR)", simulated.TailValueAtRisk(0.995), exact.TailValueAtRisk(0.995));

        Console.WriteLine();
        Console.WriteLine("closed form: E[S] = E[N] E[X] = "
            + $"{book.ExpectedLoss:N0}, sd {book.StandardDeviationOfLoss:N0}");
        Console.WriteLine();
        Console.WriteLine($"to pin the mean of this book to within 0.5%, at 95% confidence,");
        Console.WriteLine("takes "
            + $"{MonteCarloEngine.TrialsForRelativeError(book.CoefficientOfVariation, 0.005):N0}"
            + " simulated years.");

        void Report(string label, double left, double right)
        {
            double difference = right == 0 ? 0 : (left - right) / right;
            Console.WriteLine($"{label,-18}{left,16:N0}{right,16:N0}{difference,14:P2}");
        }
    }

    // ------------------------------------------------------------------ reinsurance

    private static void Reinsure()
    {
        Heading("4. reinsurance");

        CollectiveRiskModel book = Book();
        const double subjectPremium = 4_500_000;

        var quotaShareOnly = new ReinsuranceProgramme("A: 40% quota share")
            .Add(new QuotaShare(0.40, subjectPremium, cedingCommission: 0.28));

        var excessOnly = new ReinsuranceProgramme("B: two excess of loss layers")
            .Add(new ExcessOfLoss(500_000, 1_500_000, premium: 320_000,
                reinstatements: 2, reinstatementCost: 1.0))
            .Add(new ExcessOfLoss(2_000_000, 8_000_000, premium: 95_000,
                reinstatements: 1, reinstatementCost: 0.5));

        var full = new ReinsuranceProgramme("C: both, plus a stop loss")
            .Add(new QuotaShare(0.20, subjectPremium, cedingCommission: 0.28))
            .Add(new ExcessOfLoss(500_000, 1_500_000, premium: 260_000,
                reinstatements: 2, reinstatementCost: 1.0))
            .Add(new ExcessOfLoss(2_000_000, 8_000_000, premium: 80_000,
                reinstatements: 1, reinstatementCost: 0.5))
            .Add(StopLoss.FromLossRatios(subjectPremium, 0.95, 1.40, premium: 210_000));

        foreach (ReinsuranceProgramme programme in new[] { quotaShareOnly, excessOnly, full })
        {
            Console.WriteLine(programme.Analyse(book, 120_000, seed: 4711).Report());
            Console.WriteLine();
        }

        Console.WriteLine("the quota share cedes a great deal and removes no volatility at all:");
        Console.WriteLine("the retention is a scaled copy of the gross, so it is proportionally");
        Console.WriteLine("just as uncertain. It buys capital relief and capacity, not");
        Console.WriteLine("protection against a large loss. That is what the layers do.");
        Console.WriteLine();

        var layer = new ExcessOfLoss(500_000, 1_500_000, premium: 320_000);
        Console.WriteLine($"1,500,000 xs 500,000, priced exactly rather than simulated:");
        Console.WriteLine($"  expected recovery  {layer.ExpectedCededLoss(book),14:N0}"
            + "   = E[N] x E[layer], both in closed form");
        Console.WriteLine($"  premium            {layer.Premium,14:N0}");
        Console.WriteLine($"  rate on line       {layer.RateOnLine,14:P2}");
        Console.WriteLine($"  payback period     {layer.PaybackPeriod,14:F1} years");
    }

    // ------------------------------------------------------------------ reserving

    private static void Reserve()
    {
        Heading("5. reserving");

        double[][] incremental =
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

        LossTriangle triangle = LossTriangle.FromIncremental(incremental,
            Enumerable.Range(1981, 10).Select(y => y.ToString()));

        Console.WriteLine("the Taylor and Ashe (1983) triangle, cumulative:");
        Console.WriteLine();
        Console.WriteLine(triangle.Render(""));

        var mack = new MackChainLadder(triangle);
        Console.WriteLine(mack.Report());

        Console.WriteLine("published figures for this triangle: reserve 18,680,856, "
            + "standard error 2,447,095");
        Console.WriteLine($"computed here:                      reserve "
            + $"{mack.TotalReserve:N0}, standard error {mack.TotalStandardError:N0}");
        Console.WriteLine();

        double[] premiums = [.. Enumerable.Range(0, 10).Select(i => 6_000_000.0 + i * 500_000)];

        var capeCod = new CapeCod(triangle, premiums);
        Console.WriteLine(capeCod.Report());

        var bf = BornhuetterFerguson.FromLossRatio(triangle, premiums, capeCod.EstimatedLossRatio);
        Console.WriteLine(bf.Report());

        Console.WriteLine("the three methods, side by side:");
        Console.WriteLine($"  chain ladder            {mack.Deterministic.TotalReserve,16:N0}");
        Console.WriteLine($"  Bornhuetter-Ferguson    {bf.TotalReserve,16:N0}");
        Console.WriteLine($"  Cape Cod                {capeCod.TotalReserve,16:N0}");
        Console.WriteLine();
        Console.WriteLine("they differ almost entirely on the newest accident year, which the");
        Console.WriteLine("chain ladder projects from a single observation multiplied by "
            + $"{mack.Deterministic.FactorToUltimate(0):F1}.");
    }
}
