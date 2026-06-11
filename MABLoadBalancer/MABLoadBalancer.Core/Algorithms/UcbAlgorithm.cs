using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.Core.Algorithms;

/// <summary>
/// Upper Confidence Bound (UCB) algorithm for Multi-Armed Bandit
/// Balances exploration and exploitation via confidence intervals
/// </summary>
public class UcbAlgorithm : IMabAlgorithm
{
    private readonly double _explorationFactor;

    private int _totalPulls = 0;

    public string Name => $"UCB (c={_explorationFactor:F1})";

    /// <param name="explorationFactor">Exploration factor (usually √2 ≈ 1.41)</param>
    public UcbAlgorithm(double explorationFactor = 1.41)
    {
        _explorationFactor = explorationFactor;
    }

    public WorkerNode SelectWorker(List<WorkerNode> workers)
    {
        if (workers == null || workers.Count == 0)
            throw new ArgumentException("Workers list cannot be empty");

        var healthyWorkers = workers.Where(w => w.IsHealthy).ToList();
        if (healthyWorkers.Count == 0)
            healthyWorkers = workers;

        _totalPulls++;

        // Firstly try each worker at least once
        var unexploredWorkers = healthyWorkers.Where(w => w.PullCount == 0).ToList();
        if (unexploredWorkers.Count != 0)
        {
            return unexploredWorkers.First();
        }

        // UCB formula: UCB(i) = averageReward(i) + c * sqrt(ln(totalPulls) / pulls(i))
        var bestWorker = healthyWorkers
            .Select(w => new
            {
                Worker = w,
                UCBValue = CalculateUCB(w, _totalPulls)
            })
            .OrderByDescending(x => x.UCBValue)
            .First()
            .Worker;

        return bestWorker;
    }

    private double CalculateUCB(WorkerNode worker, int totalPulls)
    {
        if (worker.PullCount == 0)
            return double.MaxValue; // Unlimited confidence for the unexplored worker

        // Exploitation term: AverageReward
        double exploitationTerm = worker.AverageReward;

        // Exploration term: confidence interval
        double explorationTerm = _explorationFactor * Math.Sqrt(Math.Log(totalPulls) / worker.PullCount);

        return exploitationTerm + explorationTerm;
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
    }
}