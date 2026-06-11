using Microsoft.AspNetCore.Mvc;
using MABLoadBalancer.Core.Services;
using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LoadBalancerController : ControllerBase
{
    private readonly LoadBalancerService _loadBalancer;
    private readonly ILogger<LoadBalancerController> _logger;

    public LoadBalancerController(LoadBalancerService loadBalancer, ILogger<LoadBalancerController> logger)
    {
        _loadBalancer = loadBalancer;
        _logger = logger;
    }

    [HttpPost("request")]
    public async Task<ActionResult<RequestResult>> ExecuteRequest(
        [FromQuery] string strategy = "epsilon-greedy-01",
        [FromQuery] WorkerMode mode = WorkerMode.Simple)
    {
        try
        {
            var result = await _loadBalancer.ExecuteRequestAsync(strategy, mode);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing request with strategy {Strategy}", strategy);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("batch")]
    public async Task<ActionResult<BatchResponse>> ExecuteBatch(
        [FromQuery] string strategy = "epsilon-greedy-01",
        [FromQuery] int count = 100,
        [FromQuery] int concurrency = 10,
        [FromQuery] WorkerMode mode = WorkerMode.Simple)
    {
        try
        {
            var results = await _loadBalancer.ExecuteBatchAsync(strategy, count, concurrency, mode);
            var stats = _loadBalancer.GetStatistics(strategy);

            return Ok(new BatchResponse
            {
                TotalRequests = results.Count,
                SuccessfulRequests = results.Count(r => r.Success),
                FailedRequests = results.Count(r => !r.Success),
                AverageLatency = results.Where(r => r.Success).Average(r => r.LatencyMs),
                Statistics = stats,
                Results = [.. results.Take(10)] // only first 10 for example
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing batch with strategy {Strategy}", strategy);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("compare")]
    public async Task<ActionResult<ComparisonStats>> CompareStrategies(
        [FromQuery] int requestsPerStrategy = 100,
        [FromQuery] int concurrency = 10,
        [FromQuery] WorkerMode mode = WorkerMode.Simple)
    {
        try
        {
            _loadBalancer.ResetAll();

            foreach (var strategy in _loadBalancer.Strategies.Keys)
            {
                _logger.LogInformation("Testing strategy: {Strategy}", strategy);
                await _loadBalancer.ExecuteBatchAsync(strategy, requestsPerStrategy, concurrency, mode);
                _loadBalancer.ResetWorkers();
            }

            var comparison = _loadBalancer.CompareStrategies();
            return Ok(comparison);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error comparing strategies");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpGet("strategies")]
    public ActionResult<List<string>> GetStrategies()
    {
        return Ok(_loadBalancer.Strategies.Keys.ToList());
    }

    [HttpGet("workers")]
    public ActionResult<List<WorkerNode>> GetWorkers()
    {
        return Ok(_loadBalancer.Workers);
    }

    [HttpPost("reset")]
    public ActionResult Reset()
    {
        _loadBalancer.ResetAll();
        return Ok(new { message = "Statistics reset successfully" });
    }

    [HttpPost("health-check")]
    public async Task<ActionResult> PerformHealthCheck()
    {
        await _loadBalancer.PerformHealthCheckAsync();
        return Ok(new { message = "Health check completed", workers = _loadBalancer.Workers });
    }
}

public class BatchResponse
{
    public int TotalRequests { get; set; }

    public int SuccessfulRequests { get; set; }

    public int FailedRequests { get; set; }

    public double AverageLatency { get; set; }

    public LoadBalancerStats Statistics { get; set; } = new();

    public List<RequestResult> Results { get; set; } = [];
}