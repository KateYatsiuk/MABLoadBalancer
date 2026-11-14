using Microsoft.AspNetCore.Mvc;
using MABLoadBalancer.API.Models;
using MABLoadBalancer.Core.Services;
using MABLoadBalancer.Core.Models;
using MABLoadBalancer.API.Services;

namespace MABLoadBalancer.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LoadBalancerController : ControllerBase
{
    private readonly LoadBalancerService _loadBalancer;
    private readonly ExperimentReportWriterService _experimentReportWriterService;
    private readonly ILogger<LoadBalancerController> _logger;

    public LoadBalancerController(
        LoadBalancerService loadBalancer,
        ExperimentReportWriterService experimentReportWriterService,
        ILogger<LoadBalancerController> logger)
    {
        _loadBalancer = loadBalancer;
        _experimentReportWriterService = experimentReportWriterService;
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
                Results = [.. results.Take(10)]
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
                var scenarioResetResults = await _loadBalancer.ResetWorkerScenariosAsync();
                if (scenarioResetResults.Any(result => !result.Value))
                {
                    throw new InvalidOperationException(
                        $"Could not reset the worker degradation scenario before testing strategy '{strategy}'.");
                }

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

    [HttpPost("experiment")]
    public async Task<ActionResult<ExperimentReport>> RunExperiment(
        [FromBody] ExperimentRequest request)
    {
        try
        {
            var report = await _loadBalancer.RunExperimentAsync(request);
            var path = await _experimentReportWriterService.SaveAsync(report);
            _logger.LogInformation("Experiment report {ExperimentId} saved to {Path}", report.Id, path);
            return Ok(report);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running experiment");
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

    [HttpGet("scenario")]
    public async Task<ActionResult<WorkerScenarioStatus>> GetScenario()
    {
        return Ok(await _loadBalancer.GetWorkerScenarioAsync());
    }

    [HttpPut("scenario")]
    public async Task<ActionResult<WorkerScenarioStatus>> UpdateScenario([FromBody] WorkerScenarioSettings settings)
    {
        if (settings.StartRequest < 1 || settings.EndRequest < settings.StartRequest ||
            settings.MinDelay < 0 || settings.MaxDelay <= settings.MinDelay ||
            settings.ErrorRate < 0 || settings.ErrorRate > 1)
        {
            return BadRequest(new { error = "Invalid worker degradation scenario settings." });
        }

        return Ok(await _loadBalancer.UpdateWorkerScenarioAsync(settings));
    }

    [HttpPost("reset-scenario")]
    public async Task<ActionResult> ResetWorkerScenarios()
    {
        var results = await _loadBalancer.ResetWorkerScenariosAsync();
        var failedWorkers = results.Where(result => !result.Value).Select(result => result.Key).ToList();

        if (failedWorkers.Count > 0)
        {
            return StatusCode(502, new
            {
                error = "Failed to reset the scenario for one or more workers.",
                workers = results
            });
        }

        return Ok(new
        {
            message = "Worker scenarios reset successfully.",
            workers = results
        });
    }

    [HttpPost("health-check")]
    public async Task<ActionResult> PerformHealthCheck()
    {
        await _loadBalancer.PerformHealthCheckAsync();
        return Ok(new { message = "Health check completed", workers = _loadBalancer.Workers });
    }
}