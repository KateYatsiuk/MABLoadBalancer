namespace MABLoadBalancer.Core.Models;


public enum WorkerMode
{
    Simple,
    Risky,
    Compute
}

/// <summary>
/// Representation of a backend worker (server)
/// </summary>
public class WorkerNode
{
    public string Id { get; set; } = string.Empty;

    public string Endpoint { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    // MAB statistics
    public int PullCount { get; set; } = 0;

    public double TotalReward { get; set; } = 0.0;

    public double AverageReward => PullCount > 0 ? TotalReward / PullCount : 0.0;

    // Performance metrics
    public double AverageLatency { get; private set; }

    public int SuccessCount { get; set; }

    public int FailureCount { get; set; }

    public double SuccessRate => (SuccessCount + FailureCount) > 0
        ? (double)SuccessCount / (SuccessCount + FailureCount)
        : 0.0;

    // For computing sliding avg latency
    private readonly List<double> _latencyHistory = [];

    private const int MaxHistorySize = 100;

    private const int MaxFailuresBeforeUnhealthy = 10;

    public bool IsHealthy { get; set; } = true;

    public DateTime LastHealthCheck { get; set; } = DateTime.UtcNow;

    public void RecordLatency(double latency)
    {
        _latencyHistory.Add(latency);
        if (_latencyHistory.Count > MaxHistorySize)
        {
            _latencyHistory.RemoveAt(0);
        }

        AverageLatency = _latencyHistory.Average();
    }

    public void RecordSuccess(double latency, double reward)
    {
        PullCount++;
        SuccessCount++;
        TotalReward += reward;
        RecordLatency(latency);
    }

    public void RecordFailure()
    {
        PullCount++;
        FailureCount++;
        IsHealthy = FailureCount < MaxFailuresBeforeUnhealthy;
    }

    public void Reset()
    {
        PullCount = 0;
        TotalReward = 0;
        SuccessCount = 0;
        FailureCount = 0;
        _latencyHistory.Clear();
        AverageLatency = 0;
        IsHealthy = true;
    }
}
