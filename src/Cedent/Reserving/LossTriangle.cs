using System.Text;

namespace Cedent.Reserving;

/// <summary>
/// A loss development triangle: what each accident period had paid or incurred, as at each
/// subsequent development period.
/// </summary>
/// <remarks>
/// <para>
/// The shape is the point. The oldest accident year has been watched for ten years and the
/// newest for one, so the data forms a triangle and the question is what fills in the rest of
/// the square. Everything in this namespace is a different answer to that.
/// </para>
/// <para>
/// Held cumulatively, because every reserving method here is stated in cumulative terms, and
/// converting back and forth is where sign errors breed. Incremental figures -- which is how
/// data usually arrives -- go in through <see cref="FromIncremental"/>, which does the
/// accumulation once.
/// </para>
/// </remarks>
public sealed class LossTriangle
{
    private readonly double[][] _cumulative;

    /// <summary>Labels for the accident periods, for reports.</summary>
    public IReadOnlyList<string> Origins { get; }

    public int Periods => _cumulative.Length;

    private LossTriangle(double[][] cumulative, IReadOnlyList<string> origins)
    {
        _cumulative = cumulative;
        Origins = origins;
    }

    /// <summary>
    /// Builds from cumulative figures, one row per accident period, each row one entry shorter
    /// than the one above.
    /// </summary>
    public static LossTriangle FromCumulative(IEnumerable<IEnumerable<double>> rows,
        IEnumerable<string>? origins = null)
    {
        double[][] data = rows.Select(row => row.ToArray()).ToArray();
        Validate(data);
        return new LossTriangle(data, Label(data.Length, origins));
    }

    /// <summary>
    /// Builds from incremental figures -- what was paid <em>during</em> each development period
    /// rather than by the end of it, which is how a payments extract normally arrives.
    /// </summary>
    public static LossTriangle FromIncremental(IEnumerable<IEnumerable<double>> rows,
        IEnumerable<string>? origins = null)
    {
        double[][] data = rows.Select(row =>
        {
            double[] values = row.ToArray();
            double running = 0;
            for (int i = 0; i < values.Length; i++)
            {
                running += values[i];
                values[i] = running;
            }
            return values;
        }).ToArray();

        Validate(data);
        return new LossTriangle(data, Label(data.Length, origins));
    }

    private static void Validate(double[][] data)
    {
        if (data.Length == 0)
        {
            throw new ArgumentException("a triangle needs at least one accident period");
        }
        for (int i = 0; i < data.Length; i++)
        {
            int expected = data[0].Length - i;
            if (data[i].Length != expected)
            {
                throw new ArgumentException(
                    $"row {i} has {data[i].Length} entries; a triangle wants {expected}. "
                    + "A ragged triangle usually means a row was pasted with a trailing figure "
                    + "from the diagonal, which every development factor below it would then "
                    + "silently absorb.");
            }
        }
    }

    private static IReadOnlyList<string> Label(int count, IEnumerable<string>? origins)
    {
        if (origins is not null)
        {
            string[] given = origins.ToArray();
            if (given.Length != count)
            {
                throw new ArgumentException(
                    $"{given.Length} labels for {count} accident periods", nameof(origins));
            }
            return given;
        }
        return Enumerable.Range(1, count).Select(i => $"period {i}").ToArray();
    }

    /// <summary>How many development periods the given accident period has been observed for.</summary>
    public int ObservedPeriods(int origin) => _cumulative[origin].Length;

    /// <summary>The cumulative amount for an accident period at a development period.</summary>
    public double Cumulative(int origin, int development) => _cumulative[origin][development];

    /// <summary>Whether a cell is inside the observed triangle.</summary>
    public bool IsObserved(int origin, int development)
        => origin < Periods && development < _cumulative[origin].Length;

    /// <summary>The amount paid during a single development period.</summary>
    public double Incremental(int origin, int development)
        => development == 0
            ? _cumulative[origin][0]
            : _cumulative[origin][development] - _cumulative[origin][development - 1];

    /// <summary>The latest figure for each accident period -- the leading diagonal.</summary>
    public double Latest(int origin) => _cumulative[origin][^1];

    /// <summary>Everything reported so far, across all accident periods.</summary>
    public double TotalReported => Enumerable.Range(0, Periods).Sum(Latest);

    /// <summary>
    /// Age-to-age factors for one development step, one per accident period that has both ends.
    /// </summary>
    public IEnumerable<double> IndividualFactors(int development)
    {
        for (int origin = 0; origin < Periods; origin++)
        {
            if (IsObserved(origin, development + 1) && _cumulative[origin][development] != 0)
            {
                yield return _cumulative[origin][development + 1] / _cumulative[origin][development];
            }
        }
    }

    public string Render(string title = "loss triangle")
    {
        var text = new StringBuilder();
        text.AppendLine(title);

        text.Append($"{"origin",-12}");
        for (int d = 0; d < Periods; d++)
        {
            text.Append($"{d + 1,14}");
        }
        text.AppendLine();

        for (int origin = 0; origin < Periods; origin++)
        {
            text.Append($"{Origins[origin],-12}");
            for (int d = 0; d < _cumulative[origin].Length; d++)
            {
                text.Append($"{_cumulative[origin][d],14:N0}");
            }
            text.AppendLine();
        }
        return text.ToString();
    }
}
