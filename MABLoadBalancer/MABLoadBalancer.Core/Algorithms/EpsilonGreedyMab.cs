using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.Core.Algorithms;

/// <summary>
/// Epsilon-Greedy algorithm for Multi-Armed Bandit
/// Balance between exploration and exploitation
/// </summary>
public class EpsilonGreedyMab : IMabAlgorithm
{
    private readonly Random _random = new();

    private readonly double _epsilon;

    private readonly bool _decayEpsilon;

    private double _currentEpsilon;

    private int _totalPulls = 0;

    public string Name => $"Epsilon-Greedy (ε={_epsilon:F2})";

    /// <param name="epsilon">exploration probability (usually 0.1 - 0.3)</param>
    /// <param name="decayEpsilon">Lower epsilon with time</param>
    public EpsilonGreedyMab(double epsilon = 0.1, bool decayEpsilon = false)
    {
        _epsilon = epsilon;
        _currentEpsilon = epsilon;
        _decayEpsilon = decayEpsilon;
    }

    public WorkerNode SelectWorker(List<WorkerNode> workers)
    {
        if (workers == null || workers.Count == 0)
            throw new ArgumentException("Workers list cannot be empty");

        var healthyWorkers = workers.Where(w => w.IsHealthy).ToList();
        if (healthyWorkers.Count == 0)
            healthyWorkers = workers; // Fallback to all workers if none healthy

        _totalPulls++;

        // Decay epsilon over time (optional)
        if (_decayEpsilon)
        {
            _currentEpsilon = _epsilon / Math.Sqrt(_totalPulls);
        }

        // Exploration: choose random worker
        if (_random.NextDouble() < _currentEpsilon)
        {
            return healthyWorkers[_random.Next(healthyWorkers.Count)];
        }

        // Exploitation: choose worker with the highest avg reward
        var bestWorker = healthyWorkers
            .OrderByDescending(w => w.AverageReward)
            .ThenByDescending(w => w.PullCount) // if reward ==, take the most explored one
            .FirstOrDefault();

        // If not all workers were used, choose random
        if (bestWorker == null || bestWorker.PullCount == 0)
        {
            return healthyWorkers[_random.Next(healthyWorkers.Count)];
        }

        return bestWorker;
    }

    public void UpdateStatistics(WorkerNode worker, RequestResult result)
    {
        if (result.Success)
        {
            worker.RecordSuccess(result.LatencyMs, result.Reward);
        }
        else
        {
            worker.RecordFailure();
        }
    }

    public void Reset()
    {
        _totalPulls = 0;
        _currentEpsilon = _epsilon;
    }
}