using Cedent.Distributions;
using Cedent.Risk;

namespace Cedent.Reinsurance;

/// <summary>
/// What a treaty did to one year's claims.
/// </summary>
/// <param name="Ceded">Recovered from the reinsurer.</param>
/// <param name="Retained">Left with the cedent.</param>
/// <param name="ReinstatementPremium">Extra premium triggered by the recoveries.</param>
/// <param name="RetainedByClaim">
/// Each claim as the cedent still holds it, so the next treaty in the programme sees what this
/// one left rather than the original loss.
/// </param>
public readonly record struct Cession(
    double Ceded,
    double Retained,
    double ReinstatementPremium,
    double[] RetainedByClaim);

/// <summary>
/// A reinsurance treaty: something that takes part of a year's claims off the cedent.
/// </summary>
/// <remarks>
/// Treaties are applied to the individual claims rather than to the annual total, because most
/// of them care about the individual claims. A per-risk excess of loss responds to each claim
/// separately, and giving it only the aggregate would let a year of many small claims trigger a
/// cover that in reality would never have been touched.
/// </remarks>
public interface ITreaty
{
    string Name { get; }

    /// <summary>The reinsurance premium the cedent pays before any reinstatements.</summary>
    double Premium { get; }

    Cession Apply(IReadOnlyList<double> claims);
}

/// <summary>
/// Quota share: the reinsurer takes a fixed proportion of every claim, and of every premium.
/// </summary>
/// <remarks>
/// <para>
/// The simplest treaty there is, and the one that does the least for volatility. Ceding forty
/// per cent of every claim also cedes forty per cent of the expected profit, and it leaves the
/// coefficient of variation of the retained book exactly where it was -- the retention is a
/// scaled copy of the gross, so it is proportionally just as volatile.
/// </para>
/// <para>
/// It is bought anyway, and for real reasons: it relieves capital, it buys capacity to write
/// more business, and the ceding commission is a genuine transfer of expense. What it does not
/// do is protect against a large loss, which is what an excess of loss is for.
/// </para>
/// </remarks>
public sealed class QuotaShare : ITreaty
{
    /// <summary>The proportion ceded, between zero and one.</summary>
    public double CededShare { get; }

    /// <summary>The commission the reinsurer pays back on the ceded premium.</summary>
    public double CedingCommission { get; }

    /// <summary>The subject premium the share is taken from.</summary>
    public double SubjectPremium { get; }

    public QuotaShare(double cededShare, double subjectPremium, double cedingCommission = 0)
    {
        if (cededShare is <= 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(cededShare), cededShare,
                "a quota share cedes between zero and all of the risk");
        }
        if (cedingCommission is < 0 or >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(cedingCommission), cedingCommission,
                "a ceding commission is a proportion of the ceded premium");
        }
        CededShare = cededShare;
        SubjectPremium = subjectPremium;
        CedingCommission = cedingCommission;
    }

    public string Name => $"{CededShare:P0} quota share";

    /// <summary>The ceded premium, net of the commission the reinsurer returns.</summary>
    public double Premium => SubjectPremium * CededShare * (1 - CedingCommission);

    public Cession Apply(IReadOnlyList<double> claims)
    {
        double ceded = 0;
        double[] retained = new double[claims.Count];

        for (int i = 0; i < claims.Count; i++)
        {
            double share = claims[i] * CededShare;
            ceded += share;
            retained[i] = claims[i] - share;
        }
        return new Cession(ceded, claims.Sum() - ceded, 0, retained);
    }
}

/// <summary>
/// Excess of loss: the reinsurer pays the part of a loss inside a layer.
/// </summary>
/// <remarks>
/// <para>
/// The treaty that actually protects against a large claim, and the one with the details that
/// matter.
/// </para>
/// <h2>Per risk or per occurrence</h2>
/// <para>
/// A per-risk cover applies the layer to each claim separately; a per-occurrence cover applies
/// it to the total of the claims arising from one event. For a windstorm that damages four
/// hundred houses, the difference is the whole cover: four hundred claims of 50,000 each pierce
/// nothing at all on a 1m xs 500k per-risk layer, and pierce it many times over per occurrence.
/// </para>
/// <h2>Reinstatements</h2>
/// <para>
/// A layer is not an unlimited supply of cover. With <c>n</c> reinstatements it can pay at most
/// <c>(n + 1)</c> times its limit in a year, and each reinstatement is normally paid for --
/// pro rata to the amount reinstated, so using half the limit costs half a reinstatement
/// premium. Modelling the layer without them overstates the protection in exactly the years
/// where it is needed most, which is the only reason anybody buys it.
/// </para>
/// </remarks>
public sealed class ExcessOfLoss : ITreaty
{
    public double Attachment { get; }

    public double Limit { get; }

    /// <summary>Whether the layer applies to each claim or to the year's total.</summary>
    public bool PerOccurrence { get; }

    /// <summary>How many times the limit may be reinstated. Zero means one full limit only.</summary>
    public int Reinstatements { get; }

    /// <summary>The cost of a full reinstatement, as a proportion of the layer premium.</summary>
    public double ReinstatementCost { get; }

    public double Premium { get; }

    public ExcessOfLoss(double attachment, double limit, double premium,
        int reinstatements = int.MaxValue, double reinstatementCost = 0, bool perOccurrence = false)
    {
        if (attachment < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attachment), attachment, "cannot be negative");
        }
        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "a layer needs a width");
        }
        if (reinstatements < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(reinstatements), reinstatements,
                "a negative number of reinstatements is not a cover");
        }
        Attachment = attachment;
        Limit = limit;
        Premium = premium;
        Reinstatements = reinstatements;
        ReinstatementCost = reinstatementCost;
        PerOccurrence = perOccurrence;
    }

    public string Name
    {
        get
        {
            string reinstatements = Reinstatements == int.MaxValue
                ? "unlimited reinstatements"
                : $"{Reinstatements} reinstatement{(Reinstatements == 1 ? "" : "s")}";
            return $"{Limit:N0} xs {Attachment:N0} "
                + $"{(PerOccurrence ? "per occurrence" : "per risk")}, {reinstatements}";
        }
    }

    /// <summary>The most this layer can pay in one year.</summary>
    public double AggregateLimit => Reinstatements == int.MaxValue
        ? double.PositiveInfinity
        : Limit * (Reinstatements + 1);

    public Cession Apply(IReadOnlyList<double> claims)
    {
        double aggregateLimit = AggregateLimit;
        double cededSoFar = 0;
        double[] retained = new double[claims.Count];

        if (PerOccurrence)
        {
            double total = claims.Sum();
            double ceded = Math.Min(Math.Max(total - Attachment, 0), Limit);
            ceded = Math.Min(ceded, aggregateLimit);

            // Spread the recovery back over the claims in proportion, so that a following
            // treaty sees a sensible set of retained claims. Any split is a convention; this
            // one keeps the retained total right and does not concentrate the benefit on one
            // arbitrary claim.
            for (int i = 0; i < claims.Count; i++)
            {
                retained[i] = total <= 0 ? 0 : claims[i] * (1 - ceded / total);
            }
            return new Cession(ceded, total - ceded, ReinstatementPremiumFor(ceded), retained);
        }

        for (int i = 0; i < claims.Count; i++)
        {
            double inLayer = Math.Min(Math.Max(claims[i] - Attachment, 0), Limit);

            // The annual aggregate limit binds across claims, so a claim arriving after the
            // cover is exhausted recovers nothing however large it is.
            double available = aggregateLimit - cededSoFar;
            double recovered = Math.Min(inLayer, Math.Max(0, available));

            cededSoFar += recovered;
            retained[i] = claims[i] - recovered;
        }

        return new Cession(cededSoFar, claims.Sum() - cededSoFar,
            ReinstatementPremiumFor(cededSoFar), retained);
    }

    /// <summary>
    /// The reinstatement premium triggered by a year's recoveries, charged pro rata.
    /// </summary>
    /// <remarks>
    /// The first full limit is covered by the original premium; each further limit has to be
    /// bought back. Recovering half a limit reinstates half a limit and costs half a
    /// reinstatement premium, which is what "pro rata to amount" means on a slip.
    /// </remarks>
    public double ReinstatementPremiumFor(double ceded)
    {
        if (ReinstatementCost <= 0 || Reinstatements <= 0 || ceded <= 0)
        {
            return 0;
        }
        double limitsUsed = ceded / Limit;
        double reinstated = Math.Min(Math.Max(limitsUsed, 0), Reinstatements);
        return reinstated * Premium * ReinstatementCost;
    }

    /// <summary>
    /// The expected cost of this layer, computed rather than simulated.
    /// </summary>
    /// <remarks>
    /// For a per-risk layer with unlimited reinstatements this is exactly
    /// <c>E[N] * E[layer]</c>, and both pieces are in closed form. It ignores the annual
    /// aggregate limit, so with reinstatements it is an upper bound rather than the answer --
    /// which is the honest thing for it to be, and the difference is exactly what the
    /// simulation is there to measure.
    /// </remarks>
    public double ExpectedCededLoss(CollectiveRiskModel model)
    {
        if (PerOccurrence)
        {
            throw new InvalidOperationException(
                "a per-occurrence layer has no closed form here: it depends on the distribution "
                + "of the annual total, not of a single claim. Simulate it, or price it off a "
                + "Panjer aggregate.");
        }
        return model.Frequency.Mean * model.Severity.LayerExpectedValue(Attachment, Limit);
    }

    /// <summary>Premium over limit -- how reinsurers quote a layer's price.</summary>
    public double RateOnLine => Limit <= 0 ? 0 : Premium / Limit;

    /// <summary>Years of premium needed to repay one full limit.</summary>
    public double PaybackPeriod => Premium <= 0 ? double.PositiveInfinity : Limit / Premium;
}

/// <summary>
/// Surplus share: proportional, but with the proportion set by the size of the risk.
/// </summary>
/// <remarks>
/// <para>
/// The cedent keeps one "line" -- a fixed retention -- of every risk and cedes the rest, up to
/// a maximum number of lines. So a risk at or below the line is kept whole, and one at five
/// times the line is ceded four fifths.
/// </para>
/// <para>
/// This is what a quota share is not: it is proportional, so it is simple to administer and it
/// shares the fortunes of each risk, and it also concentrates the cession on the large risks,
/// which is where the volatility actually is. The catch is that it needs a sum insured per
/// risk, not just a claim amount -- so the model has to carry exposure, not only loss.
/// </para>
/// </remarks>
public sealed class SurplusShare : ITreaty
{
    /// <summary>The retention, in sum insured.</summary>
    public double Line { get; }

    /// <summary>How many further lines the treaty will take.</summary>
    public int Lines { get; }

    public double Premium { get; }

    private readonly IReadOnlyList<double> _sumsInsured;

    /// <param name="line">The retention, in sum insured.</param>
    /// <param name="lines">How many further lines the treaty will take.</param>
    /// <param name="premium">The ceded premium.</param>
    /// <param name="sumsInsured">
    /// The sum insured of the risk each claim came from, in the same order as the claims.
    /// </param>
    public SurplusShare(double line, int lines, double premium, IReadOnlyList<double> sumsInsured)
    {
        if (line <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(line), line, "a line must be positive");
        }
        if (lines < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lines), lines, "at least one line");
        }
        Line = line;
        Lines = lines;
        Premium = premium;
        _sumsInsured = sumsInsured;
    }

    public string Name => $"{Lines}-line surplus, {Line:N0} line";

    /// <summary>The share of a risk that is ceded, given its sum insured.</summary>
    public double CededShareFor(double sumInsured)
    {
        if (sumInsured <= Line)
        {
            return 0;
        }
        double capacity = Line * (1 + Lines);
        double covered = Math.Min(sumInsured, capacity);
        return (covered - Line) / sumInsured;
    }

    public Cession Apply(IReadOnlyList<double> claims)
    {
        if (claims.Count != _sumsInsured.Count)
        {
            throw new ArgumentException(
                $"{claims.Count} claims but {_sumsInsured.Count} sums insured. A surplus treaty "
                + "cedes by the size of the risk, so it needs one for each claim.", nameof(claims));
        }

        double ceded = 0;
        double[] retained = new double[claims.Count];

        for (int i = 0; i < claims.Count; i++)
        {
            double share = CededShareFor(_sumsInsured[i]);
            double amount = claims[i] * share;
            ceded += amount;
            retained[i] = claims[i] - amount;
        }
        return new Cession(ceded, claims.Sum() - ceded, 0, retained);
    }
}

/// <summary>
/// Aggregate stop loss: cover on the year's total, whatever it is made of.
/// </summary>
/// <remarks>
/// The last line of defence, and the one that responds to the risk an excess of loss cannot
/// see: a year of many medium claims, none of them large enough to pierce a per-risk layer, but
/// far too many of them. Usually attached as a loss ratio rather than an amount, which is how
/// <see cref="FromLossRatios"/> builds it.
/// </remarks>
public sealed class StopLoss : ITreaty
{
    public double Attachment { get; }

    public double Limit { get; }

    public double Premium { get; }

    public StopLoss(double attachment, double limit, double premium)
    {
        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "a layer needs a width");
        }
        Attachment = attachment;
        Limit = limit;
        Premium = premium;
    }

    /// <summary>Builds from loss ratio points, which is how a stop loss is normally written.</summary>
    public static StopLoss FromLossRatios(double subjectPremium, double attachingRatio,
        double exhaustingRatio, double premium)
    {
        if (exhaustingRatio <= attachingRatio)
        {
            throw new ArgumentOutOfRangeException(nameof(exhaustingRatio), exhaustingRatio,
                "the cover has to exhaust above where it attaches");
        }
        return new StopLoss(subjectPremium * attachingRatio,
            subjectPremium * (exhaustingRatio - attachingRatio), premium);
    }

    public string Name => $"stop loss {Limit:N0} xs {Attachment:N0}";

    public Cession Apply(IReadOnlyList<double> claims)
    {
        double total = claims.Sum();
        double ceded = Math.Min(Math.Max(total - Attachment, 0), Limit);

        double[] retained = new double[claims.Count];
        for (int i = 0; i < claims.Count; i++)
        {
            retained[i] = total <= 0 ? 0 : claims[i] * (1 - ceded / total);
        }
        return new Cession(ceded, total - ceded, 0, retained);
    }
}
