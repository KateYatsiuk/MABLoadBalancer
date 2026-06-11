using Microsoft.AspNetCore.Mvc;
using System.Drawing;

namespace MABLoadBalancer.Workers.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WorkerController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly Random _random = new();

    public WorkerController(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Simulation of request with configurable latency
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<WorkerResponse>> DoWork()
    {
        var minDelay = _configuration.GetValue<int>("WorkerDelay:Min", 50);
        var maxDelay = _configuration.GetValue<int>("WorkerDelay:Max", 100);
        var workerName = _configuration.GetValue<string>("WorkerName", "Worker");

        var delay = _random.Next(minDelay, maxDelay);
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
        var minDelay = _configuration.GetValue<int>("WorkerDelay:Min", 50);
        var maxDelay = _configuration.GetValue<int>("WorkerDelay:Max", 100);
        var workerName = _configuration.GetValue<string>("WorkerName", "Worker");

        if (_random.NextDouble() < errorRate)
        {
            return StatusCode(500, new { error = "Simulated worker failure" });
        }

        var delay = _random.Next(minDelay, maxDelay);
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
    /// CPU-intensive operation
    /// </summary>
    /// TODO: check details
    [HttpGet("compute")]
    public async Task<ActionResult<WorkerResponse>> DoCompute([FromQuery] int size = 200)
    {
        var minDelay = _configuration.GetValue<int>("WorkerDelay:Min", 50);
        var maxDelay = _configuration.GetValue<int>("WorkerDelay:Max", 100);
        var workerName = _configuration.GetValue<string>("WorkerName", "Worker");
        var delay = _random.Next(minDelay, maxDelay);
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
}

public class WorkerResponse
{
    public string WorkerName { get; set; } = string.Empty;

    public int ProcessingTimeMs { get; set; }

    public DateTime Timestamp { get; set; }

    public string Message { get; set; } = string.Empty;

    public object? Data { get; set; }
}