using Microsoft.AspNetCore.Mvc;
using MABLoadBalancer.Workers.Models;

namespace MABLoadBalancer.Workers.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WorkerController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly WorkerRequestState _requestState;

    public WorkerController(IConfiguration configuration, WorkerRequestState requestState)
    {
        _configuration = configuration;
        _requestState = requestState;
    }

    /// <summary>
    /// Simulation of request with configurable latency
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<WorkerResponse>> DoWork()
    {
        var (minDelay, maxDelay, workerName) = GetWorkerConfig();
        var delay = Random.Shared.Next(minDelay, maxDelay);
        await Task.Delay(delay);

        return Ok(new WorkerResponse
        {
            WorkerName = workerName,
            ProcessingTimeMs = delay,
            Timestamp = DateTime.UtcNow,
            Message = $"Request processed by {workerName}"
        });
    }

    /// <summary>
    /// Perform operation with given probability of error
    /// </summary>
    [HttpGet("risky")]
    public async Task<ActionResult<WorkerResponse>> DoRiskyWork([FromQuery] double errorRate = 0.1)
    {
        var (minDelay, maxDelay, workerName) = GetWorkerConfig();
        var requestNumber = Interlocked.Increment(ref _requestState.RiskyRequestCount);
        var behavior = GetRiskyBehavior(requestNumber, minDelay, maxDelay, errorRate);

        if (Random.Shared.NextDouble() < behavior.ErrorRate)
        {
            return StatusCode(500, new { error = "Simulated worker failure" });
        }

        var delay = Random.Shared.Next(behavior.MinDelay, behavior.MaxDelay);
        await Task.Delay(delay);

        return Ok(new WorkerResponse
        {
            WorkerName = workerName,
            ProcessingTimeMs = delay,
            Timestamp = DateTime.UtcNow,
            Message = $"Risky request processed by {workerName}"
        });
    }

    /// <summary>
    /// CPU-intensive operation - matrix multiplication
    /// </summary>
    /// TODO: check details
    [HttpGet("compute")]
    public async Task<ActionResult<WorkerResponse>> DoCompute([FromQuery] int size = 200)
    {
        var (minDelay, maxDelay, workerName) = GetWorkerConfig();
        var delay = Random.Shared.Next(minDelay, maxDelay);
        await Task.Delay(delay);

        var startTime = DateTime.UtcNow;

        double[,] a = new double[size, size];
        double[,] b = new double[size, size];
        double[,] c = new double[size, size];

        var rnd = new Random(1);

        for (int i = 0; i < size; i++)
            for (int j = 0; j < size; j++)
            {
                a[i, j] = rnd.NextDouble();
                b[i, j] = rnd.NextDouble();
            }

        for (int i = 0; i < size; i++)
            for (int j = 0; j < size; j++)
                for (int k = 0; k < size; k++)
                    c[i, j] += a[i, k] * b[k, j];

        double checksum = c[size - 1, size - 1];

        var processingTime = (DateTime.UtcNow - startTime).TotalMilliseconds;

        return Ok(new WorkerResponse
        {
            WorkerName = workerName,
            ProcessingTimeMs = (int)processingTime,
            Timestamp = DateTime.UtcNow,
            Message = $"Compute task completed by {workerName}",
            Data = new { size, checksum }
        });
    }

    private (int MinDelay, int MaxDelay, string WorkerName) GetWorkerConfig() =>
    (
        _configuration.GetValue<int>("WorkerDelay:Min", 50),
        _configuration.GetValue<int>("WorkerDelay:Max", 100),
        _configuration.GetValue<string>("WorkerName", "Worker")!
    );

    private (int MinDelay, int MaxDelay, double ErrorRate) GetRiskyBehavior(
        long requestNumber,
        int normalMinDelay,
        int normalMaxDelay,
        double normalErrorRate)
    {
        var enabled = _configuration.GetValue<bool>("WorkerDegradation:Enabled", false);
        var startRequest = _configuration.GetValue<long>("WorkerDegradation:StartRequest", 101);
        var endRequest = _configuration.GetValue<long>("WorkerDegradation:EndRequest", 200);

        if (!enabled || requestNumber < startRequest || requestNumber > endRequest)
        {
            return (normalMinDelay, normalMaxDelay, normalErrorRate);
        }

        var minDelay = _configuration.GetValue<int>("WorkerDegradation:MinDelay", 800);
        var maxDelay = _configuration.GetValue<int>("WorkerDegradation:MaxDelay", 1000);
        var errorRate = _configuration.GetValue<double>("WorkerDegradation:ErrorRate", 0.3);

        return (
            Math.Max(0, minDelay),
            Math.Max(minDelay + 1, maxDelay),
            Math.Clamp(errorRate, 0, 1));
    }
}

public sealed class WorkerRequestState
{
    public long RiskyRequestCount;
}