using Cedent.Numerics;
using Cedent.Risk;

namespace Cedent.Simulation;

/// <summary>
/// Runs a simulation many times and collects the outcomes.
/// </summary>
/// <remarks>
/// <para>
/// The engineering point of this class is that <b>the answer does not depend on the number of
/// threads</b>. Each trial gets its own random source, derived from the run's seed and the
/// trial's index, so trial 4,271 draws the same numbers whether it ran first, last, or on a
/// different machine. A shared generator behind a lock would be reproducible only for a fixed
/// thread count on a fixed schedule, which is not reproducible at all -- and reproducibility is
/// not a nicety here. It is what lets a capital figure be recomputed and defended.
/// </para>
/// <para>
/// The cost is one generator construction per trial. That is four multiplications, against a
/// trial that draws a claim count and then that many claim sizes, so it disappears into the
/// noise.
/// </para>
/// </remarks>
public sealed class MonteCarloEngine
{
    public int Trials { get; }

    public ulong Seed { get; }

    /// <summary>Whether to spread the trials across cores.</summary>
    public bool Parallel { get; }

    public MonteCarloEngine(int trials, ulong seed = 20240101, bool parallel = true)
    {
        if (trials < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(trials), trials,
                "a simulation of fewer than two trials has no distribution to report");
        }
        Trials = trials;
        Seed = seed;
        Parallel = parallel;
    }

    /// <summary>Runs an arbitrary per-trial function.</summary>
    public LossDistribution Run(Func<RandomSource, double> trial)
    {
        double[] outcomes = new double[Trials];

        if (Parallel && Trials >= 5_000)
        {
            System.Threading.Tasks.Parallel.For(0, Trials, index =>
            {
                outcomes[index] = trial(SourceFor(index));
            });
        }
        else
        {
            for (int index = 0; index < Trials; index++)
            {
                outcomes[index] = trial(SourceFor(index));
            }
        }
        return new LossDistribution(outcomes);
    }

    /// <summary>Runs a collective risk model for the given number of years.</summary>
    public LossDistribution Run(CollectiveRiskModel model) => Run(model.SampleAggregate);

    /// <summary>
    /// Runs a trial that produces several figures at once -- gross loss, ceded, retained --
    /// keeping them aligned so that the same simulated year appears in each distribution.
    /// </summary>
    /// <remarks>
    /// Running three separate simulations for gross, ceded and net would give three correct
    /// marginal distributions and destroy every relationship between them. The retained
    /// distribution would not be the gross minus the ceded in any single year, and the whole
    /// point of a reinsurance analysis is what happens in the years that are bad.
    /// </remarks>
    public MultiwayResult RunMultiway(int outputs, Action<RandomSource, double[]> trial)
    {
        if (outputs < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(outputs), outputs, "at least one output");
        }

        double[][] collected = new double[outputs][];
        for (int i = 0; i < outputs; i++)
        {
            collected[i] = new double[Trials];
        }

        if (Parallel && Trials >= 5_000)
        {
            System.Threading.Tasks.Parallel.For(0, Trials, index =>
            {
                double[] buffer = new double[outputs];
                trial(SourceFor(index), buffer);
                for (int i = 0; i < outputs; i++)
                {
                    collected[i][index] = buffer[i];
                }
            });
        }
        else
        {
            double[] buffer = new double[outputs];
            for (int index = 0; index < Trials; index++)
            {
                Array.Clear(buffer);
                trial(SourceFor(index), buffer);
                for (int i = 0; i < outputs; i++)
                {
                    collected[i][index] = buffer[i];
                }
            }
        }
        return new MultiwayResult(collected);
    }

    /// <summary>
    /// The random source for one trial: fixed by the run's seed and the trial's index, and by
    /// nothing else.
    /// </summary>
    private RandomSource SourceFor(int index) => new RandomSource(Seed).Split((ulong)index + 1);

    /// <summary>
    /// How many trials are needed for the mean to be known to within a given relative error.
    /// </summary>
    /// <remarks>
    /// From the coefficient of variation and the square-root law. Worth computing before a run
    /// rather than after: a book with a coefficient of variation of three needs about
    /// 1.4 million years to pin its mean to within half a percent, and finding that out from a
    /// disappointing standard error afterwards is an expensive way to learn it.
    /// </remarks>
    public static int TrialsForRelativeError(double coefficientOfVariation, double relativeError,
        double confidence = 0.95)
    {
        double z = SpecialFunctions.NormalQuantile(1 - (1 - confidence) / 2);
        double needed = Math.Pow(z * coefficientOfVariation / relativeError, 2);
        return (int)Math.Ceiling(needed);
    }
}

/// <summary>Several aligned outcome series from one simulation run.</summary>
public sealed class MultiwayResult
{
    private readonly double[][] _series;

    public MultiwayResult(double[][] series) => _series = series;

    public int Outputs => _series.Length;

    public LossDistribution this[int index] => new(_series[index]);

    /// <summary>The raw aligned values, so a caller can pair up the same simulated year.</summary>
    public IReadOnlyList<double> Series(int index) => _series[index];

    /// <summary>
    /// Pearson correlation between two of the series.
    /// </summary>
    /// <remarks>
    /// The reason the series are kept aligned. The correlation between a gross loss and its
    /// reinsurance recovery is what says whether the cover responds in the years that hurt.
    /// </remarks>
    public double Correlation(int first, int second)
    {
        double[] x = _series[first];
        double[] y = _series[second];

        double meanX = x.Average();
        double meanY = y.Average();

        double covariance = 0;
        double varianceX = 0;
        double varianceY = 0;

        for (int i = 0; i < x.Length; i++)
        {
            double dx = x[i] - meanX;
            double dy = y[i] - meanY;
            covariance += dx * dy;
            varianceX += dx * dx;
            varianceY += dy * dy;
        }

        double denominator = Math.Sqrt(varianceX * varianceY);
        return denominator <= 0 ? 0 : covariance / denominator;
    }
}
