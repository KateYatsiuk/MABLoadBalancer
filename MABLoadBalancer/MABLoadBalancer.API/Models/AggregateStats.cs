namespace MABLoadBalancer.API.Models;

public class AggregateStats
{
    public int TotalWorkers { get; set; }

    public int HealthyWorkers { get; set; }

    public int TotalStrategies { get; set; }

    public Dictionary<string, StrategyOverview> StrategyStats { get; set; } = new();
}

public class StrategyOverview
{
    public string Name { get; set; } = string.Empty;

    public int TotalRequests { get; set; }

    public double AverageLatency { get; set; }

    public double SuccessRate { get; set; }
}
