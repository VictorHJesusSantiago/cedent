using System.Text;

namespace Cedent.Rating;

/// <summary>
/// The facts about a risk that the rating plan looks at.
/// </summary>
/// <remarks>
/// A loose bag of values rather than a typed record, because a rating plan is data: motor rates
/// on age and vehicle group, property on construction and flood zone, and a plan that had to be
/// a C# type would need a recompile every time an underwriter added a factor. What is not loose
/// is the lookup -- asking for a factor that the risk has no value for is an error, not a
/// silent one.
/// </remarks>
public sealed class RiskProfile
{
    private readonly Dictionary<string, object> _attributes = new(StringComparer.OrdinalIgnoreCase);

    public string Reference { get; }

    public RiskProfile(string reference) => Reference = reference;

    public RiskProfile With(string name, object value)
    {
        _attributes[name] = value;
        return this;
    }

    public bool Has(string name) => _attributes.ContainsKey(name);

    public object? Value(string name) => _attributes.GetValueOrDefault(name);

    public string Text(string name)
        => _attributes.TryGetValue(name, out object? value)
            ? value?.ToString() ?? string.Empty
            : throw new KeyNotFoundException(
                $"the risk {Reference} has no value for '{name}', which the rating plan needs. "
                + $"It knows about: {string.Join(", ", _attributes.Keys.Order())}");

    public double Number(string name)
    {
        object value = _attributes.TryGetValue(name, out object? found)
            ? found
            : throw new KeyNotFoundException(
                $"the risk {Reference} has no value for '{name}', which the rating plan needs. "
                + $"It knows about: {string.Join(", ", _attributes.Keys.Order())}");

        return value switch
        {
            double d => d,
            int i => i,
            long l => l,
            decimal m => (double)m,
            string s when double.TryParse(s, out double parsed) => parsed,
            _ => throw new InvalidOperationException(
                $"'{name}' on risk {Reference} is {value.GetType().Name}, not a number"),
        };
    }

    public IReadOnlyDictionary<string, object> Attributes => _attributes;
}

/// <summary>
/// One rating factor: a lookup from something about the risk to a multiplier.
/// </summary>
/// <remarks>
/// <para>
/// Every factor is <b>relative to one</b>. A relativity of 1.35 means thirty-five per cent more
/// than the base rate, and the base rate is defined as the rate for a risk whose every factor
/// is one. That convention is what makes a multiplicative plan readable -- an underwriter can
/// see at a glance which characteristics are being charged for and by how much -- and it is
/// why <see cref="BaseLevel"/> exists to be checked.
/// </para>
/// </remarks>
public sealed class RatingFactor
{
    private readonly Dictionary<string, double> _relativities;
    private readonly Func<RiskProfile, string> _classify;

    public string Name { get; }

    /// <summary>The level whose relativity is one, if there is one.</summary>
    public string? BaseLevel { get; }

    private RatingFactor(string name, Func<RiskProfile, string> classify,
        Dictionary<string, double> relativities, string? baseLevel)
    {
        Name = name;
        _classify = classify;
        _relativities = relativities;
        BaseLevel = baseLevel;
    }

    /// <summary>A factor that looks up a categorical attribute in a table.</summary>
    public static RatingFactor Categorical(string name, string attribute,
        IReadOnlyDictionary<string, double> relativities)
    {
        var table = new Dictionary<string, double>(relativities, StringComparer.OrdinalIgnoreCase);
        Validate(name, table);

        return new RatingFactor(name, risk => risk.Text(attribute), table,
            table.FirstOrDefault(pair => Math.Abs(pair.Value - 1) < 1e-9).Key);
    }

    /// <summary>
    /// A factor that puts a numeric attribute into bands.
    /// </summary>
    /// <param name="name">The factor's name, as it appears on the quote.</param>
    /// <param name="attribute">The numeric attribute of the risk to band.</param>
    /// <param name="bands">Upper bounds, in order. The last band catches everything above.</param>
    public static RatingFactor Banded(string name, string attribute,
        IReadOnlyList<(double UpTo, double Relativity)> bands)
    {
        if (bands.Count == 0)
        {
            throw new ArgumentException("a banded factor needs at least one band", nameof(bands));
        }
        for (int i = 1; i < bands.Count; i++)
        {
            if (bands[i].UpTo <= bands[i - 1].UpTo)
            {
                throw new ArgumentException(
                    $"the bands of '{name}' are not in increasing order: {bands[i - 1].UpTo} is "
                    + $"followed by {bands[i].UpTo}. Out-of-order bands mean the first matching "
                    + "band is not the right one, and every risk above the fold is misrated.",
                    nameof(bands));
            }
        }

        var table = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var labels = new List<string>();

        for (int i = 0; i < bands.Count; i++)
        {
            string label = i == bands.Count - 1
                ? $"over {bands[i - 1].UpTo:N0}"
                : i == 0 ? $"up to {bands[0].UpTo:N0}"
                : $"{bands[i - 1].UpTo:N0} to {bands[i].UpTo:N0}";
            labels.Add(label);
            table[label] = bands[i].Relativity;
        }
        Validate(name, table);

        return new RatingFactor(name, risk =>
        {
            double value = risk.Number(attribute);
            for (int i = 0; i < bands.Count - 1; i++)
            {
                if (value <= bands[i].UpTo)
                {
                    return labels[i];
                }
            }
            return labels[^1];
        }, table, table.FirstOrDefault(pair => Math.Abs(pair.Value - 1) < 1e-9).Key);
    }

    private static void Validate(string name, Dictionary<string, double> table)
    {
        foreach ((string level, double relativity) in table)
        {
            if (relativity <= 0)
            {
                throw new ArgumentException(
                    $"'{name}' gives level '{level}' a relativity of {relativity}. A "
                    + "multiplicative factor of zero or below produces a zero or negative "
                    + "premium, which no amount of downstream loading recovers.");
            }
        }
    }

    /// <summary>The level a risk falls into.</summary>
    public string LevelFor(RiskProfile risk) => _classify(risk);

    /// <summary>The multiplier for a risk.</summary>
    public double RelativityFor(RiskProfile risk)
    {
        string level = _classify(risk);
        if (_relativities.TryGetValue(level, out double relativity))
        {
            return relativity;
        }
        throw new KeyNotFoundException(
            $"the rating factor '{Name}' has no relativity for '{level}'. Known levels: "
            + $"{string.Join(", ", _relativities.Keys.Order())}. Defaulting to one here would "
            + "quietly rate an unknown risk as if it were an average one.");
    }

    public IReadOnlyDictionary<string, double> Relativities => _relativities;
}
