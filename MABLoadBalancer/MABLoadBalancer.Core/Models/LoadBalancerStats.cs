namespace MABLoadBalancer.Core.Models;

public class LoadBalancerStats
{
    public string AlgorithmName { get; set; } = string.Empty;

    public int TotalRequests { get; set; }

    public int SuccessfulRequests { get; set; }

    public int FailedRequests { get; set; }

    public double AverageLatency { get; set; }

    public double MinLatency { get; set; }

    public double MaxLatency { get; set; }

    public double TotalReward { get; set; }

    public double AverageReward { get; set; }

    public DateTime StartTime { get; set; } = DateTime.UtcNow;

    public DateTime LastUpdateTime { get; set; } = DateTime.UtcNow;

    public Dictionary<string, WorkerStats> WorkerStatistics { get; set; } = new();

    public double SuccessRate => TotalRequests > 0
        ? (double)SuccessfulRequests / TotalRequests * 100
        : 0;

    /// <summary>
    /// Evaluation metric combining reliability and latency.
    /// This is separate from the reward used internally by MAB algorithms.
    /// </summary>
    public double QualityScore =>
        SuccessfulRequests > 0 && AverageLatency > 0
            ? (SuccessRate / 100.0) * (1000.0 / AverageLatency)
            : 0;

    public TimeSpan Uptime => DateTime.UtcNow - StartTime;
}

public class WorkerStats
{
    public string WorkerId { get; set; } = string.Empty;

    public string WorkerName { get; set; } = string.Empty;

    public int RequestCount { get; set; }

    public int SuccessCount { get; set; }

    public int FailureCount { get; set; }

    public double AverageLatency { get; set; }

    public double AverageReward { get; set; }

    public double TotalReward { get; set; }

    public double SelectionPercentage { get; set; }

    public bool IsHealthy { get; set; } = true;
}

/// <summary>
/// Comparison statistics between algorithms
/// </summary>
public class ComparisonStats
{
    public Dictionary<string, LoadBalancerStats> AlgorithmStats { get; set; } = [];

    public string BestAlgorithm { get; set; } = string.Empty;

    public double BestAverageLatency { get; set; }

    public double BestQualityScore { get; set; }

    public DateTime ComparisonTime { get; set; } = DateTime.UtcNow;
}