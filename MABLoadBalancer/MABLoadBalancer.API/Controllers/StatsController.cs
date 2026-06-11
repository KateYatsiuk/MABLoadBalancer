using Microsoft.AspNetCore.Mvc;
using MABLoadBalancer.Core.Services;
using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StatsController : ControllerBase
{
    private readonly LoadBalancerService _loadBalancer;

    public StatsController(LoadBalancerService loadBalancer)
    {
        _loadBalancer = loadBalancer;
    }

    [HttpGet("{strategy}")]
    public ActionResult<LoadBalancerStats> GetStats(string strategy)
    {
        try
        {
            var stats = _loadBalancer.GetStatistics(strategy);
            return Ok(stats);
        }
        catch (Exception ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpGet("comparison")]
    public ActionResult<ComparisonStats> GetComparison()
    {
        var comparison = _loadBalancer.CompareStrategies();
        return Ok(comparison);
    }

    [HttpGet("aggregate")]
    public ActionResult<AggregateStats> GetAggregateStats()
    {
        var aggregate = new AggregateStats
        {
            TotalWorkers = _loadBalancer.Workers.Count,
            HealthyWorkers = _loadBalancer.Workers.Count(w => w.IsHealthy),
            TotalStrategies = _loadBalancer.Strategies.Count,
            StrategyStats = new Dictionary<string, StrategyOverview>()
        };

        foreach (var strategyKey in _loadBalancer.Strategies.Keys)
        {
            try
            {
                var stats = _loadBalancer.GetStatistics(strategyKey);
                aggregate.StrategyStats[strategyKey] = new StrategyOverview
                {
                    Name = stats.AlgorithmName,
                    TotalRequests = stats.TotalRequests,
                    AverageLatency = stats.AverageLatency,
                    SuccessRate = stats.SuccessRate
                };
            }
            catch
            {
                // Ignore strategies without stats
            }
        }

        return Ok(aggregate);
    }
}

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