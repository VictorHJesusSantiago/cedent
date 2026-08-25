using System.Text;

namespace Cedent.Rating;

/// <summary>
/// One step in building up a premium, kept so that the quote can be explained.
/// </summary>
public readonly record struct RatingStep(string Description, double Factor, double RunningTotal);

/// <summary>
/// A quoted premium, with every step that produced it.
/// </summary>
/// <remarks>
/// The trail is not a debugging convenience. An underwriter has to be able to see why one risk
/// costs twice another, a regulator can ask for the derivation of any premium charged, and a
/// broker will certainly ask. A rating engine that returns a single number is unusable in all
/// three conversations.
/// </remarks>
public sealed class Quote
{
    private readonly List<RatingStep> _steps;

    public string Reference { get; }

    /// <summary>The expected cost of claims, before any loading at all.</summary>
    public double RiskPremium { get; }

    /// <summary>What the policyholder is charged.</summary>
    public double OfficePremium { get; }

    public Quote(string reference, double riskPremium, double officePremium, List<RatingStep> steps)
    {
        Reference = reference;
        RiskPremium = riskPremium;
        OfficePremium = officePremium;
        _steps = steps;
    }

    public IReadOnlyList<RatingStep> Steps => _steps;

    /// <summary>How much of the office premium is expected to be paid out in claims.</summary>
    public double ExpectedLossRatio => OfficePremium <= 0 ? 0 : RiskPremium / OfficePremium;

    /// <summary>Everything charged over and above the expected claims.</summary>
    public double Loading => OfficePremium - RiskPremium;

    public string Explain()
    {
        var text = new StringBuilder();
        text.AppendLine($"quote for {Reference}");
        foreach (RatingStep step in _steps)
        {
            string factor = double.IsNaN(step.Factor) ? "" : $"x {step.Factor,7:F4}";
            text.AppendLine($"  {step.Description,-38}{factor,12}{step.RunningTotal,14:N2}");
        }
        text.AppendLine($"  {"",-38}{"",12}{new string('-', 14)}");
        text.AppendLine($"  {"office premium",-38}{"",12}{OfficePremium,14:N2}");
        text.AppendLine($"  expected loss ratio {ExpectedLossRatio:P1}");
        return text.ToString();
    }
}

/// <summary>
/// A multiplicative rating plan: a base rate multiplied by one relativity per factor, then
/// loaded for expenses, commission and profit.
/// </summary>
/// <remarks>
/// <para>
/// Multiplicative because that is what a Poisson or gamma generalised linear model with a log
/// link produces, which is how these plans are actually fitted. The relativities come out of
/// the model as exponentiated coefficients, and the structure here is the model's own.
/// </para>
/// <h2>Loading, and the trap in it</h2>
/// <para>
/// Expenses and commission are proportions of the <em>office premium</em>, not of the risk
/// premium -- a broker takes fifteen per cent of what the customer pays, not fifteen per cent
/// of the expected claims. So the loading is a division, not a multiplication:
/// </para>
/// <code>
/// office = (risk premium + fixed expense) / (1 - commission - variable expense - profit)
/// </code>
/// <para>
/// Multiplying by <c>1 + 0.15</c> instead of dividing by <c>1 - 0.15</c> is the classic error
/// and it undercharges. At a combined loading of forty per cent the shortfall is eleven per
/// cent of the office premium, which is comfortably more than the profit margin it was meant to
/// contain.
/// </para>
/// </remarks>
public sealed class RatingEngine
{
    private readonly List<RatingFactor> _factors = [];

    public string Name { get; }

    /// <summary>The premium for a risk whose every relativity is one.</summary>
    public double BaseRate { get; }

    /// <summary>An amount per policy that does not scale with the premium.</summary>
    public double FixedExpense { get; set; }

    /// <summary>Commission, as a proportion of office premium.</summary>
    public double Commission { get; set; }

    /// <summary>Variable expenses, as a proportion of office premium.</summary>
    public double VariableExpense { get; set; }

    /// <summary>The profit and capital charge, as a proportion of office premium.</summary>
    public double ProfitLoading { get; set; }

    /// <summary>A floor, so that a heavily discounted risk still pays for its own administration.</summary>
    public double MinimumPremium { get; set; }

    public RatingEngine(string name, double baseRate)
    {
        if (baseRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseRate), baseRate, "must be positive");
        }
        Name = name;
        BaseRate = baseRate;
    }

    public RatingEngine Add(RatingFactor factor)
    {
        _factors.Add(factor);
        return this;
    }

    public IReadOnlyList<RatingFactor> Factors => _factors;

    /// <summary>Everything taken out of the office premium before claims.</summary>
    public double TotalProportionalLoading => Commission + VariableExpense + ProfitLoading;

    public Quote Rate(RiskProfile risk, double exposure = 1.0)
    {
        if (TotalProportionalLoading >= 1)
        {
            throw new InvalidOperationException(
                $"the proportional loadings on '{Name}' come to {TotalProportionalLoading:P1}, "
                + "which leaves nothing for claims. There is no premium that satisfies this.");
        }

        var steps = new List<RatingStep>();
        double running = BaseRate;
        steps.Add(new RatingStep("base rate", double.NaN, running));

        if (Math.Abs(exposure - 1) > 1e-12)
        {
            running *= exposure;
            steps.Add(new RatingStep($"exposure", exposure, running));
        }

        foreach (RatingFactor factor in _factors)
        {
            double relativity = factor.RelativityFor(risk);
            running *= relativity;
            steps.Add(new RatingStep($"{factor.Name}: {factor.LevelFor(risk)}", relativity, running));
        }

        double riskPremium = running;

        // The division, not a multiplication. See the class remarks.
        double office = (riskPremium + FixedExpense) / (1 - TotalProportionalLoading);

        if (FixedExpense > 0)
        {
            steps.Add(new RatingStep($"fixed expense +{FixedExpense:N2}", double.NaN,
                riskPremium + FixedExpense));
        }
        steps.Add(new RatingStep(
            $"loaded for commission {Commission:P0}, expense {VariableExpense:P0}, "
            + $"profit {ProfitLoading:P0}",
            1 / (1 - TotalProportionalLoading), office));

        if (office < MinimumPremium)
        {
            office = MinimumPremium;
            steps.Add(new RatingStep("minimum premium applied", double.NaN, office));
        }

        return new Quote(risk.Reference, riskPremium, office, steps);
    }

    public string Describe()
    {
        var text = new StringBuilder();
        text.AppendLine($"{Name}: base rate {BaseRate:N2}");
        foreach (RatingFactor factor in _factors)
        {
            text.AppendLine($"  {factor.Name}");
            foreach ((string level, double relativity) in factor.Relativities.OrderBy(p => p.Value))
            {
                string marker = Math.Abs(relativity - 1) < 1e-9 ? "  (base)" : "";
                text.AppendLine($"    {level,-28}{relativity,8:F3}{marker}");
            }
        }
        text.AppendLine($"  loadings: commission {Commission:P0}, expense {VariableExpense:P0}, "
            + $"profit {ProfitLoading:P0}, fixed {FixedExpense:N2}");
        return text.ToString();
    }
}
