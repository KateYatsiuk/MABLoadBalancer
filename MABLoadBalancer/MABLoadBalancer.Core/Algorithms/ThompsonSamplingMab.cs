using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.Core.Algorithms;

/// <summary>
/// Thompson Sampling algorithm for Multi-Armed Bandit
/// Bayesian approach with Beta distribution
/// </summary>
public class ThompsonSamplingMab : IMabAlgorithm
{
    private readonly Random _random = new();

    private readonly Dictionary<string, BetaDistribution> _distributions = [];

    public string Name => "Thompson Sampling";

    private class BetaDistribution
    {
        public double Alpha { get; set; } = 1.0; // Successes + 1

        public double Beta { get; set; } = 1.0; // Failures + 1

        public double Sample(Random random)
        {
            // Simple Beta sampling through Gamma distributions
            var gammaAlpha = SampleGamma(Alpha, random);
            var gammaBeta = SampleGamma(Beta, random);
            return gammaAlpha / (gammaAlpha + gammaBeta);
        }

        private static double SampleGamma(double shape, Random random)
        {
            // Marsaglia and Tsang method for Gamma sampling
            if (shape < 1.0)
            {
                return SampleGamma(shape + 1.0, random) * Math.Pow(random.NextDouble(), 1.0 / shape);
            }

            double d = shape - 1.0 / 3.0;
            double c = 1.0 / Math.Sqrt(9.0 * d);

            while (true)
            {
                double x, v;
                do
                {
                    x = SampleNormal(random);
                    v = 1.0 + c * x;
                } while (v <= 0);

                v = v * v * v;
                double u = random.NextDouble();

                double upperBound = 1.0 - 0.0331 * x * x * x * x;
                if (u < upperBound)
                    return d * v;

                double logBound = 0.5 * x * x + d * (1.0 - v + Math.Log(v));
                if (Math.Log(u) < logBound)
                    return d * v;
            }
        }

        private static double SampleNormal(Random random)
        {
            // Box-Muller transform
            double u1 = 1.0 - random.NextDouble();
            double u2 = 1.0 - random.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
        }
    }

    public WorkerNode SelectWorker(List<WorkerNode> workers)
    {
        if (workers == null || workers.Count == 0)
            throw new ArgumentException("Workers list cannot be empty");

        var healthyWorkers = workers.Where(w => w.IsHealthy).ToList();
        if (healthyWorkers.Count == 0)
            healthyWorkers = workers;

        // Initialize distributions for new workers
        foreach (var worker in healthyWorkers)
        {
            if (!_distributions.ContainsKey(worker.Id))
            {
                _distributions[worker.Id] = new BetaDistribution();
            }
        }

        // Sample from the Beta distribution of each worker and choose the best one
        var bestWorker = healthyWorkers
            .Select(w => new
            {
                Worker = w,
                SampledValue = _distributions[w.Id].Sample(_random)
            })
            .OrderByDescending(x => x.SampledValue)
            .First()
            .Worker;

        return bestWorker;
    }

    public void UpdateStatistics(WorkerNode worker, RequestResult result)
    {
        if (!_distributions.ContainsKey(worker.Id))
        {
            _distributions[worker.Id] = new BetaDistribution();
        }

        if (result.Success)
        {
            // Scale reward to [0, 1] for Beta distribution
            // Assume that reward is in the range [0, 10] (can be customized)
            double normalizedReward = Math.Min(result.Reward / 10.0, 1.0);

            // Update Beta parameters
            _distributions[worker.Id].Alpha += normalizedReward;
            _distributions[worker.Id].Beta += (1.0 - normalizedReward);

            worker.RecordSuccess(result.LatencyMs, result.Reward);
        }
        else
        {
            // If failure, increase Beta (failure)
            _distributions[worker.Id].Beta += 1.0;
            worker.RecordFailure();
        }
    }

    public void Reset()
    {
        _distributions.Clear();
    }
}