using System.Text;
using Cedent.Rating;

namespace Cedent.Underwriting;

/// <summary>What an underwriting rule concluded about a risk.</summary>
/// <remarks>
/// Ordered by severity, so that the strictest verdict any rule reaches decides the outcome.
/// That ordering is the whole arbitration mechanism: rules do not need to know about each
/// other, and adding one can only ever make the answer stricter.
/// </remarks>
public enum Verdict
{
    /// <summary>The rule is content.</summary>
    Accept = 0,

    /// <summary>The rule wants a price adjustment but not a conversation.</summary>
    Load = 1,

    /// <summary>A human has to look at this.</summary>
    Refer = 2,

    /// <summary>Not to be written at any price.</summary>
    Decline = 3,
}

/// <summary>One rule's opinion of one risk.</summary>
/// <param name="Rule">Which rule spoke.</param>
/// <param name="Verdict">What it concluded.</param>
/// <param name="Reason">Why, in words an underwriter can act on.</param>
/// <param name="Loading">
/// A multiplier on the premium. One for no change; only meaningful with
/// <see cref="Underwriting.Verdict.Load"/> or a verdict that still results in a quote.
/// </param>
public readonly record struct RuleOutcome(string Rule, Verdict Verdict, string Reason, double Loading)
{
    public static RuleOutcome Accept(string rule) => new(rule, Verdict.Accept, "", 1.0);

    public static RuleOutcome Load(string rule, double loading, string reason)
        => new(rule, Verdict.Load, reason, loading);

    public static RuleOutcome Refer(string rule, string reason)
        => new(rule, Verdict.Refer, reason, 1.0);

    public static RuleOutcome Decline(string rule, string reason)
        => new(rule, Verdict.Decline, reason, 1.0);
}

/// <summary>A single underwriting rule.</summary>
public interface IUnderwritingRule
{
    string Name { get; }

    RuleOutcome Evaluate(RiskProfile risk);
}

/// <summary>A rule written inline, from a predicate.</summary>
public sealed class Rule : IUnderwritingRule
{
    private readonly Func<RiskProfile, RuleOutcome> _evaluate;

    public string Name { get; }

    public Rule(string name, Func<RiskProfile, RuleOutcome> evaluate)
    {
        Name = name;
        _evaluate = evaluate;
    }

    public RuleOutcome Evaluate(RiskProfile risk) => _evaluate(risk);

    /// <summary>Declines a risk when a condition holds.</summary>
    public static Rule DeclineIf(string name, Func<RiskProfile, bool> condition, string reason)
        => new(name, risk => condition(risk) ? RuleOutcome.Decline(name, reason) : RuleOutcome.Accept(name));

    /// <summary>Refers a risk to a human when a condition holds.</summary>
    public static Rule ReferIf(string name, Func<RiskProfile, bool> condition, string reason)
        => new(name, risk => condition(risk) ? RuleOutcome.Refer(name, reason) : RuleOutcome.Accept(name));

    /// <summary>Loads the premium when a condition holds.</summary>
    public static Rule LoadIf(string name, Func<RiskProfile, bool> condition, double loading,
        string reason)
        => new(name, risk => condition(risk)
            ? RuleOutcome.Load(name, loading, reason)
            : RuleOutcome.Accept(name));

    /// <summary>Refers anything outside an underwriter's authority.</summary>
    public static Rule WithinAuthority(string name, string attribute, double maximum)
        => new(name, risk =>
        {
            double value = risk.Number(attribute);
            return value > maximum
                ? RuleOutcome.Refer(name,
                    $"{attribute} of {value:N0} is above the {maximum:N0} authority limit")
                : RuleOutcome.Accept(name);
        });
}

/// <summary>The decision on a risk, and everything that went into it.</summary>
public sealed class UnderwritingDecision
{
    private readonly List<RuleOutcome> _outcomes;

    public string Reference { get; }

    public Verdict Verdict { get; }

    /// <summary>The product of every loading applied.</summary>
    public double TotalLoading { get; }

    public UnderwritingDecision(string reference, List<RuleOutcome> outcomes)
    {
        Reference = reference;
        _outcomes = outcomes;

        Verdict = outcomes.Count == 0 ? Verdict.Accept : outcomes.Max(o => o.Verdict);

        // Loadings from declined rules are still recorded but not applied -- there is no
        // premium to load. Loadings from a referral are applied, because a referral usually
        // ends in a quote.
        TotalLoading = Verdict == Verdict.Decline
            ? 1.0
            : outcomes.Where(o => o.Verdict != Verdict.Decline)
                      .Aggregate(1.0, (product, o) => product * o.Loading);
    }

    public IReadOnlyList<RuleOutcome> Outcomes => _outcomes;

    /// <summary>The rules that had something to say.</summary>
    public IEnumerable<RuleOutcome> Findings => _outcomes.Where(o => o.Verdict != Verdict.Accept);

    public bool IsAccepted => Verdict is Verdict.Accept or Verdict.Load;

    public bool NeedsReferral => Verdict == Verdict.Refer;

    public bool IsDeclined => Verdict == Verdict.Decline;

    /// <summary>Why the risk was declined, or empty if it was not.</summary>
    public IEnumerable<string> DeclineReasons
        => _outcomes.Where(o => o.Verdict == Verdict.Decline).Select(o => o.Reason);

    public string Explain()
    {
        var text = new StringBuilder();
        text.AppendLine($"{Reference}: {Verdict.ToString().ToUpperInvariant()}"
            + (Math.Abs(TotalLoading - 1) > 1e-9 ? $", loading x{TotalLoading:F3}" : ""));

        foreach (RuleOutcome outcome in Findings)
        {
            string loading = Math.Abs(outcome.Loading - 1) > 1e-9 ? $" (x{outcome.Loading:F2})" : "";
            text.AppendLine($"  [{outcome.Verdict,-7}] {outcome.Rule}: {outcome.Reason}{loading}");
        }

        if (!Findings.Any())
        {
            text.AppendLine("  every rule was satisfied");
        }
        return text.ToString();
    }
}

/// <summary>
/// The underwriting rule engine: runs every rule and arbitrates between them.
/// </summary>
/// <remarks>
/// <para>
/// <b>Every rule runs, always.</b> The obvious optimisation -- stop at the first decline --
/// halves the work and produces a decision that says "declined: no flood defences" when the
/// risk was also outside authority, in an excluded trade, and had four claims in three years.
/// The underwriter then fixes the flood defences and resubmits, and is declined again for the
/// next reason down. Collecting every finding is what makes a decision actionable, and it is
/// the difference between a rule engine and a chain of if statements.
/// </para>
/// <para>
/// Arbitration is by severity: the strictest verdict any rule reached wins. That keeps the
/// rules independent of one another -- no rule needs to know what the others concluded, order
/// does not matter, and adding a rule can only make the outcome stricter, never looser.
/// </para>
/// </remarks>
public sealed class UnderwritingEngine
{
    private readonly List<IUnderwritingRule> _rules = [];

    public string Name { get; }

    public UnderwritingEngine(string name = "underwriting rules") => Name = name;

    public UnderwritingEngine Add(IUnderwritingRule rule)
    {
        _rules.Add(rule);
        return this;
    }

    public UnderwritingEngine Add(params IUnderwritingRule[] rules)
    {
        _rules.AddRange(rules);
        return this;
    }

    public IReadOnlyList<IUnderwritingRule> Rules => _rules;

    public UnderwritingDecision Evaluate(RiskProfile risk)
    {
        var outcomes = new List<RuleOutcome>(_rules.Count);

        foreach (IUnderwritingRule rule in _rules)
        {
            try
            {
                outcomes.Add(rule.Evaluate(risk));
            }
            catch (KeyNotFoundException missing)
            {
                // A rule that cannot see the data it needs has not accepted the risk -- it has
                // failed to consider it. Treating that as an acceptance is how a risk gets
                // written because a field was blank.
                outcomes.Add(RuleOutcome.Refer(rule.Name,
                    $"could not be evaluated: {missing.Message}"));
            }
        }
        return new UnderwritingDecision(risk.Reference, outcomes);
    }

    /// <summary>
    /// Underwrites and, if the risk is acceptable, rates it -- with the underwriting loadings
    /// applied.
    /// </summary>
    public (UnderwritingDecision Decision, Quote? Quote) Consider(
        RiskProfile risk, RatingEngine rating, double exposure = 1.0)
    {
        UnderwritingDecision decision = Evaluate(risk);
        if (decision.IsDeclined)
        {
            return (decision, null);
        }

        Quote quote = rating.Rate(risk, exposure * decision.TotalLoading);
        return (decision, quote);
    }

    /// <summary>Runs a whole book through the rules and counts the outcomes.</summary>
    public PortfolioDecisions EvaluateAll(IEnumerable<RiskProfile> risks)
        => new(risks.Select(Evaluate).ToList());
}

/// <summary>The outcome of underwriting a whole book.</summary>
public sealed class PortfolioDecisions
{
    public IReadOnlyList<UnderwritingDecision> Decisions { get; }

    public PortfolioDecisions(IReadOnlyList<UnderwritingDecision> decisions) => Decisions = decisions;

    public int Total => Decisions.Count;

    public int Accepted => Decisions.Count(d => d.Verdict == Verdict.Accept);

    public int Loaded => Decisions.Count(d => d.Verdict == Verdict.Load);

    public int Referred => Decisions.Count(d => d.Verdict == Verdict.Refer);

    public int Declined => Decisions.Count(d => d.Verdict == Verdict.Decline);

    /// <summary>
    /// Which rules are actually firing, most often first.
    /// </summary>
    /// <remarks>
    /// The most useful report a rule engine produces. A rule that fires on sixty per cent of
    /// submissions is not underwriting, it is a pricing signal that has been written in the
    /// wrong place; a rule that has never fired at all is either dead or wrong.
    /// </remarks>
    public IEnumerable<(string Rule, Verdict Verdict, int Count)> RuleActivity()
        => Decisions
            .SelectMany(d => d.Findings)
            .GroupBy(o => (o.Rule, o.Verdict))
            .Select(g => (g.Key.Rule, g.Key.Verdict, g.Count()))
            .OrderByDescending(x => x.Item3);

    public string Report()
    {
        var text = new StringBuilder();
        text.AppendLine($"{Total:N0} submissions");
        text.AppendLine($"  accepted  {Accepted,6:N0}  {(double)Accepted / Total,7:P1}");
        text.AppendLine($"  loaded    {Loaded,6:N0}  {(double)Loaded / Total,7:P1}");
        text.AppendLine($"  referred  {Referred,6:N0}  {(double)Referred / Total,7:P1}");
        text.AppendLine($"  declined  {Declined,6:N0}  {(double)Declined / Total,7:P1}");
        text.AppendLine();
        text.AppendLine("rules that fired:");

        foreach ((string rule, Verdict verdict, int count) in RuleActivity())
        {
            text.AppendLine($"  {rule,-42}{verdict,-9}{count,6:N0}"
                + $"{(double)count / Total,9:P1}");
        }
        return text.ToString();
    }
}
