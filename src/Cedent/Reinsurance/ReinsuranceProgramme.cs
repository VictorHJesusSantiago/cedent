using System.Text;
using Cedent.Numerics;
using Cedent.Risk;
using Cedent.Simulation;

namespace Cedent.Reinsurance;

/// <summary>
/// A stack of treaties, applied in order, each seeing what the one before it left.
/// </summary>
/// <remarks>
/// <para>
/// The order is part of the contract and not an implementation detail. Proportional treaties
/// go first -- a quota share cedes its share of the original loss -- and the excess of loss
/// layers then attach to what the cedent has retained, not to the ground-up claim. Applying
/// them the other way round produces recoveries that are wrong in both treaties at once, and
/// the total still looks plausible.
/// </para>
/// </remarks>
public sealed class ReinsuranceProgramme
{
    private readonly List<ITreaty> _treaties = [];

    public string Name { get; }

    public ReinsuranceProgramme(string name = "programme") => Name = name;

    /// <summary>Adds a treaty at the bottom of the stack, below everything already added.</summary>
    public ReinsuranceProgramme Add(ITreaty treaty)
    {
        _treaties.Add(treaty);
        return this;
    }

    public IReadOnlyList<ITreaty> Treaties => _treaties;

    /// <summary>The premium for the whole programme, before reinstatements.</summary>
    public double Premium => _treaties.Sum(t => t.Premium);

    /// <summary>Runs one year's claims through the whole stack.</summary>
    public ProgrammeResult Apply(IReadOnlyList<double> claims)
    {
        double gross = claims.Sum();
        double[] current = claims.ToArray();

        double[] cededByTreaty = new double[_treaties.Count];
        double reinstatements = 0;

        for (int i = 0; i < _treaties.Count; i++)
        {
            Cession cession = _treaties[i].Apply(current);
            cededByTreaty[i] = cession.Ceded;
            reinstatements += cession.ReinstatementPremium;
            current = cession.RetainedByClaim;
        }

        return new ProgrammeResult(gross, current.Sum(), cededByTreaty, reinstatements);
    }

    /// <summary>
    /// Simulates the programme against a loss model and reports gross, ceded and net together.
    /// </summary>
    /// <remarks>
    /// The three series come out of the same simulated years, aligned, because the question a
    /// reinsurance analysis asks is not "what is the ceded distribution" but "what does the
    /// cover do in the years that hurt". Three separate runs would answer the first and destroy
    /// the second.
    /// </remarks>
    public ProgrammeAnalysis Analyse(CollectiveRiskModel model, int trials, ulong seed = 20240101)
    {
        var engine = new MonteCarloEngine(trials, seed);

        MultiwayResult result = engine.RunMultiway(4, (random, output) =>
        {
            double[] claims = model.SampleClaims(random);
            ProgrammeResult applied = Apply(claims);

            output[0] = applied.Gross;
            output[1] = applied.TotalCeded;
            output[2] = applied.Net;
            output[3] = applied.ReinstatementPremium;
        });

        return new ProgrammeAnalysis(this, model, result);
    }

    public string Describe()
    {
        var text = new StringBuilder();
        text.AppendLine($"{Name}");
        foreach (ITreaty treaty in _treaties)
        {
            text.AppendLine($"  {treaty.Name,-58} premium {treaty.Premium,12:N0}");
        }
        text.AppendLine($"  {"total",-58}         {Premium,12:N0}");
        return text.ToString();
    }
}

/// <summary>One year, run through a programme.</summary>
public readonly record struct ProgrammeResult(
    double Gross, double Net, double[] CededByTreaty, double ReinstatementPremium)
{
    public double TotalCeded => CededByTreaty.Sum();
}

/// <summary>
/// What a programme does to a book, measured over many simulated years.
/// </summary>
public sealed class ProgrammeAnalysis
{
    private readonly ReinsuranceProgramme _programme;
    private readonly CollectiveRiskModel _model;
    private readonly MultiwayResult _result;

    public ProgrammeAnalysis(ReinsuranceProgramme programme, CollectiveRiskModel model,
        MultiwayResult result)
    {
        _programme = programme;
        _model = model;
        _result = result;

        Gross = result[0];
        Ceded = result[1];
        Net = result[2];
        ExpectedReinstatementPremium = result.Series(3).Average();
    }

    public LossDistribution Gross { get; }

    public LossDistribution Ceded { get; }

    public LossDistribution Net { get; }

    public double ExpectedReinstatementPremium { get; }

    /// <summary>The whole cost of the cover: premium plus expected reinstatements.</summary>
    public double TotalCost => _programme.Premium + ExpectedReinstatementPremium;

    /// <summary>
    /// Expected recoveries over what the cover costs.
    /// </summary>
    /// <remarks>
    /// Below one on almost every real treaty, and that is not a scandal -- the reinsurer has
    /// expenses and needs a return on the capital it puts behind the limit. What the number is
    /// for is comparing structures: a cover returning 80% of its cost is doing more work per
    /// pound than one returning 35%, whatever either of them costs in total.
    /// </remarks>
    public double ExpectedRecoveryRatio => TotalCost <= 0 ? 0 : Ceded.Mean / TotalCost;

    /// <summary>
    /// How much of the volatility the cover removes.
    /// </summary>
    /// <remarks>
    /// The number that says whether the cover is doing anything. A quota share leaves this near
    /// zero however much it cedes, because the retention is a scaled copy of the gross and is
    /// proportionally just as volatile.
    /// </remarks>
    public double VolatilityReduction => 1 - Net.CoefficientOfVariation / Gross.CoefficientOfVariation;

    /// <summary>The reduction in the one-in-two-hundred year loss, net of the cover's cost.</summary>
    public double TailReliefAt(double probability)
        => Gross.ValueAtRisk(probability) - (Net.ValueAtRisk(probability) + TotalCost);

    /// <summary>How closely the recoveries track the gross loss.</summary>
    public double Correlation => _result.Correlation(0, 1);

    /// <summary>The proportion of years in which the cover pays anything at all.</summary>
    public double ProbabilityOfRecovery => 1 - Ceded.ProbabilityOfNoLoss;

    public string Report()
    {
        var text = new StringBuilder();
        text.AppendLine(_programme.Describe());
        text.AppendLine($"measured over {Gross.Trials:N0} simulated years of {_model.Label}");
        text.AppendLine();

        text.AppendLine($"{"",-22}{"gross",16}{"ceded",16}{"net",16}");
        text.AppendLine($"{"expected loss",-22}{Gross.Mean,16:N0}{Ceded.Mean,16:N0}{Net.Mean,16:N0}");
        text.AppendLine($"{"standard deviation",-22}{Gross.StandardDeviation,16:N0}"
            + $"{Ceded.StandardDeviation,16:N0}{Net.StandardDeviation,16:N0}");
        text.AppendLine($"{"coefficient of var.",-22}{Gross.CoefficientOfVariation,16:F3}"
            + $"{Ceded.CoefficientOfVariation,16:F3}{Net.CoefficientOfVariation,16:F3}");
        text.AppendLine($"{"1-in-100",-22}{Gross.ValueAtRisk(0.99),16:N0}"
            + $"{Ceded.ValueAtRisk(0.99),16:N0}{Net.ValueAtRisk(0.99),16:N0}");
        text.AppendLine($"{"1-in-200",-22}{Gross.ValueAtRisk(0.995),16:N0}"
            + $"{Ceded.ValueAtRisk(0.995),16:N0}{Net.ValueAtRisk(0.995),16:N0}");
        text.AppendLine($"{"worst simulated",-22}{Gross.Maximum,16:N0}"
            + $"{Ceded.Maximum,16:N0}{Net.Maximum,16:N0}");
        text.AppendLine();

        text.AppendLine($"cover cost              {TotalCost,16:N0}"
            + $"   (premium {_programme.Premium:N0}"
            + $" + expected reinstatements {ExpectedReinstatementPremium:N0})");
        text.AppendLine($"expected recovery       {Ceded.Mean,16:N0}"
            + $"   ({ExpectedRecoveryRatio:P0} of cost)");
        text.AppendLine($"pays out in             {ProbabilityOfRecovery,15:P1} of years");
        text.AppendLine($"volatility removed      {VolatilityReduction,15:P1}");
        text.AppendLine($"1-in-200 relief         {TailReliefAt(0.995),16:N0}   "
            + "(after paying for the cover)");
        return text.ToString();
    }
}
