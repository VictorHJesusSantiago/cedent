using Cedent.Distributions;

namespace Cedent.Risk;

/// <summary>
/// The exact distribution of the aggregate loss, computed rather than simulated.
/// </summary>
/// <remarks>
/// <para>
/// Panjer's recursion gives the whole aggregate distribution without drawing a single random
/// number. It works because every frequency distribution used in insurance -- Poisson, binomial,
/// negative binomial -- satisfies <c>p(k) = (a + b/k) p(k-1)</c>, and that recurrence
/// propagates through the convolution:
/// </para>
/// <code>
/// f_S(0) = P_N(f_X(0))
/// f_S(s) = [ sum over j of (a + b*j/s) f_X(j) f_S(s-j) ] / (1 - a f_X(0))
/// </code>
/// <para>
/// The only approximation is the discretisation of the severity onto a lattice, and that error
/// is controlled and measurable -- unlike Monte Carlo error, which is random and only shrinks
/// as the square root of the effort.
/// </para>
/// <h2>Why it is here</h2>
/// <para>
/// Not primarily for speed. It is the <em>referee</em>. A Monte Carlo aggregate loss engine is
/// very easy to write in a way that is subtly wrong -- a claim count drawn once too often, a
/// layer applied to the wrong quantity, a variance that comes out plausible and is not the
/// right one -- and the errors are invisible because the output is random and nobody has an
/// exact answer to compare it against. This provides the exact answer.
/// </para>
/// </remarks>
public static class PanjerRecursion
{
    /// <summary>
    /// The aggregate distribution on a lattice of the given span.
    /// </summary>
    /// <param name="frequency">Must be in the <c>(a, b, 0)</c> class.</param>
    /// <param name="severity">Discretised onto the lattice by local moment matching.</param>
    /// <param name="span">The lattice width. Smaller is more accurate and slower.</param>
    /// <param name="maximumProbabilityLeftOut">
    /// How much probability may remain above the last lattice point.
    /// <para>
    /// The default is deliberately not smaller. It is a truncation tolerance on a heavy tail,
    /// and the reach it demands grows like the severity's own quantile function: asking a
    /// Pareto with alpha near one for all but 1e-10 of its probability asks for a lattice with
    /// billions of points, on a recursion that is quadratic in that count. One in a million is
    /// far below anything a 99.5th percentile or a stop loss depends on, and it is computable.
    /// </para>
    /// </param>
    public static AggregateLattice Compute(
        IFrequencyDistribution frequency,
        ISeverityDistribution severity,
        double span,
        double maximumProbabilityLeftOut = 1e-6)
    {
        if (!frequency.SupportsPanjer())
        {
            throw new ArgumentException(
                $"{frequency.Name} is not in the (a, b, 0) class, so Panjer's recursion does not "
                + "apply to it. Simulate instead.", nameof(frequency));
        }
        if (span <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(span), span, "the lattice span must be positive");
        }

        // Where the lattice has to reach, worked out once. The moments alone are not enough:
        // an aggregate loss is right-skewed, often heavily, so a multiple of the standard
        // deviation understates the reach exactly when the severity is heavy-tailed and the
        // tail is what was being asked about. For a compound distribution the far tail behaves
        // like the severity's own tail thinned by the claim count, which gives the second
        // estimate below.
        var model = new CollectiveRiskModel(frequency, severity);
        double fromMoments = model.ExpectedLoss + 12 * model.StandardDeviationOfLoss;
        // Aimed an order of magnitude past the tolerance. The estimate is asymptotic, so
        // sizing the lattice to land exactly on the tolerance lands just the wrong side of it
        // about half the time -- and the quantile function grows slowly enough that the extra
        // margin is cheap.
        double targetTail = maximumProbabilityLeftOut / (10 * Math.Max(1, frequency.Mean));
        double fromTail = model.ExpectedLoss + severity.Quantile(1 - targetTail);
        double reach = Math.Max(fromMoments, double.IsFinite(fromTail) ? fromTail : fromMoments);

        int size = Math.Max(64, (int)Math.Min(int.MaxValue / 2, Math.Ceiling(reach / span) + 2));

        // The recursion is quadratic in the number of lattice points, so the span is not a free
        // parameter -- it is the whole cost model. Growing the lattice until the mass is
        // captured would be the obvious fix and is the wrong one: each doubling quadruples the
        // work, so a heavy tail turns a fast calculation into one that never finishes. Refusing
        // immediately, and saying what to do about it, is far more useful than a progress bar.
        if (size > MaximumLatticePoints)
        {
            throw new InvalidOperationException(
                $"this aggregate needs a lattice reaching {reach:N0} to hold "
                + $"{1 - maximumProbabilityLeftOut:P10} of its probability, which is "
                + $"{size:N0} points at a span of {span:N0} -- and the recursion is quadratic "
                + $"in that count. Use a span of at least {reach / MaximumLatticePoints:N0}, "
                + "or simulate instead: a tail this heavy is where Monte Carlo earns its keep.");
        }

        double[] aggregate = Recurse(frequency, severity, span, size);
        double notCaptured = 1 - aggregate.Sum();

        return new AggregateLattice(span, aggregate, notCaptured, maximumProbabilityLeftOut);
    }

    /// <summary>
    /// The largest lattice the recursion will attempt.
    /// </summary>
    /// <remarks>
    /// The recursion is quadratic in this number, so it is a time budget rather than a memory
    /// one: a quarter of a million points is some tens of billions of inner iterations in the
    /// worst case, and the severity cutoff below usually brings it far below that.
    /// </remarks>
    private const int MaximumLatticePoints = 250_000;

    private static double[] Recurse(
        IFrequencyDistribution frequency, ISeverityDistribution severity, double span, int size)
    {
        double a = frequency.PanjerA;
        double b = frequency.PanjerB;

        double[] severityMass = Discretise(severity, span, size);
        double[] aggregate = new double[size];

        // How far the severity actually carries probability. Beyond this the masses are zero
        // to machine precision and multiplying by them is pure cost -- and for a light-tailed
        // severity on a long lattice that is the great majority of the work, which turns the
        // recursion from quadratic in the lattice into linear in it.
        int significant = size - 1;
        while (significant > 1 && severityMass[significant] < 1e-300)
        {
            significant--;
        }

        // f_S(0) is the probability generating function of N evaluated at f_X(0), which is the
        // probability that every claim rounds to zero. For a Poisson that is exp(lambda(f0-1)),
        // and the general form covers the whole class through the same recurrence.
        aggregate[0] = ProbabilityGeneratingFunction(frequency, severityMass[0]);

        double denominator = 1 - a * severityMass[0];
        if (Math.Abs(denominator) < 1e-300)
        {
            throw new InvalidOperationException(
                "the recursion is degenerate: almost all severity mass sits at zero on this "
                + "lattice. Use a smaller span.");
        }

        for (int s = 1; s < size; s++)
        {
            double sum = 0;
            int upper = Math.Min(s, significant);
            for (int j = 1; j <= upper; j++)
            {
                double mass = severityMass[j];
                if (mass == 0)
                {
                    continue;
                }
                sum += (a + b * j / s) * mass * aggregate[s - j];
            }
            aggregate[s] = sum / denominator;
        }
        return aggregate;
    }

    /// <summary>
    /// The probability generating function of the frequency, evaluated at a point.
    /// </summary>
    /// <remarks>
    /// Computed from the recurrence rather than from a closed form per distribution, which
    /// keeps this in step with whatever else joins the <c>(a, b, 0)</c> class. Summing
    /// <c>p(k) z^k</c> directly converges quickly because <c>z</c> here is a probability.
    /// </remarks>
    private static double ProbabilityGeneratingFunction(IFrequencyDistribution frequency, double z)
    {
        double total = 0;
        double power = 1;

        for (int k = 0; k < 100_000; k++)
        {
            double term = frequency.Probability(k) * power;
            total += term;
            power *= z;

            if (k > 10 && term < 1e-18 && power < 1e-18)
            {
                break;
            }
        }
        return total;
    }

    /// <summary>
    /// Puts a continuous severity onto a lattice, preserving its mean exactly.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The method of local moment matching. The obvious alternative -- assigning each cell the
    /// probability that the claim falls inside it -- is simpler and shifts the mean, because
    /// every claim in a cell is moved to the cell's centre and the severity is not symmetric
    /// within it. On a skewed severity the drift is systematic rather than random, so a finer
    /// lattice reduces it only linearly.
    /// </para>
    /// <para>
    /// This construction instead sets the masses so that the discretised mean is the true mean
    /// for any span. It is written entirely in terms of limited expected values, which every
    /// severity in this library provides in closed form -- which is a large part of why they
    /// are there.
    /// </para>
    /// </remarks>
    public static double[] Discretise(ISeverityDistribution severity, double span, int size)
    {
        double[] mass = new double[size];

        // f(0) = 1 - E[X ^ h] / h
        mass[0] = 1 - severity.LimitedExpectedValue(span) / span;

        for (int j = 1; j < size - 1; j++)
        {
            // f(j) = (2 E[X ^ jh] - E[X ^ (j-1)h] - E[X ^ (j+1)h]) / h
            double middle = severity.LimitedExpectedValue(j * span);
            double below = severity.LimitedExpectedValue((j - 1) * span);
            double above = severity.LimitedExpectedValue((j + 1) * span);
            mass[j] = Math.Max(0, (2 * middle - below - above) / span);
        }

        // Everything beyond the lattice piles onto its last point. That overstates the largest
        // claims and is the right way round: the alternative silently loses them, and a
        // reinsurance layer priced off a severity with its tail deleted comes out cheap.
        double assigned = 0;
        for (int j = 0; j < size - 1; j++)
        {
            assigned += mass[j];
        }
        mass[size - 1] = Math.Max(0, 1 - assigned);
        return mass;
    }
}

/// <summary>
/// An aggregate loss distribution held as probabilities on an evenly spaced lattice.
/// </summary>
public sealed class AggregateLattice
{
    private readonly double[] _mass;
    private readonly double[] _cumulative;

    public double Span { get; }

    /// <summary>The probability that fell off the end of the lattice.</summary>
    public double ProbabilityNotCaptured { get; }

    public AggregateLattice(double span, double[] mass, double notCaptured, double tolerance)
    {
        Span = span;
        _mass = mass;
        ProbabilityNotCaptured = notCaptured;

        if (notCaptured > tolerance)
        {
            throw new InvalidOperationException(
                $"the lattice stopped with {notCaptured:E3} of the probability still above its "
                + "last point, which would understate every tail measure taken from it. Extend "
                + "the lattice or widen the span.");
        }

        _cumulative = new double[mass.Length];
        double running = 0;
        for (int i = 0; i < mass.Length; i++)
        {
            running += mass[i];
            _cumulative[i] = running;
        }
    }

    public int Size => _mass.Length;

    public double ProbabilityAt(int index) => _mass[index];

    public double Mean
    {
        get
        {
            double total = 0;
            for (int i = 0; i < _mass.Length; i++)
            {
                total += i * Span * _mass[i];
            }
            return total;
        }
    }

    public double Variance
    {
        get
        {
            double mean = Mean;
            double total = 0;
            for (int i = 0; i < _mass.Length; i++)
            {
                double value = i * Span;
                total += (value - mean) * (value - mean) * _mass[i];
            }
            return total;
        }
    }

    public double StandardDeviation => Math.Sqrt(Variance);

    public double Cdf(double loss)
    {
        int index = (int)Math.Floor(loss / Span);
        if (index < 0)
        {
            return 0;
        }
        return index >= _cumulative.Length ? 1 : _cumulative[index];
    }

    /// <summary>Value at risk: the smallest loss the aggregate stays below with the given
    /// probability.</summary>
    public double ValueAtRisk(double probability)
    {
        for (int i = 0; i < _cumulative.Length; i++)
        {
            if (_cumulative[i] >= probability)
            {
                return i * Span;
            }
        }
        return (_cumulative.Length - 1) * Span;
    }

    /// <summary>
    /// Tail value at risk: the average loss given that the value at risk has been exceeded.
    /// </summary>
    public double TailValueAtRisk(double probability)
    {
        double threshold = ValueAtRisk(probability);
        double weight = 0;
        double weighted = 0;

        for (int i = 0; i < _mass.Length; i++)
        {
            double value = i * Span;
            if (value >= threshold)
            {
                weight += _mass[i];
                weighted += value * _mass[i];
            }
        }
        return weight <= 0 ? threshold : weighted / weight;
    }

    /// <summary>The expected loss in a layer of the aggregate -- an aggregate stop loss.</summary>
    public double ExpectedLossInLayer(double attachment, double limit)
    {
        double total = 0;
        for (int i = 0; i < _mass.Length; i++)
        {
            double value = i * Span;
            total += Math.Min(Math.Max(value - attachment, 0), limit) * _mass[i];
        }
        return total;
    }
}
