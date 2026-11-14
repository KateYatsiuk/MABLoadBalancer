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
        var requestNumber = _requestState.NextRiskyRequestNumber();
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

    [HttpGet("scenario")]
    public ActionResult<WorkerScenarioStatus> GetScenario() => Ok(_requestState.GetStatus());

    [HttpPut("scenario")]
    public ActionResult<WorkerScenarioStatus> UpdateScenario([FromBody] WorkerScenarioSettings settings)
    {
        if (settings.StartRequest < 1 || settings.EndRequest < settings.StartRequest ||
            settings.MinDelay < 0 || settings.MaxDelay <= settings.MinDelay ||
            settings.ErrorRate < 0 || settings.ErrorRate > 1)
        {
            return BadRequest(new { error = "Invalid worker degradation scenario settings." });
        }

        _requestState.UpdateSettings(settings);
        return Ok(_requestState.GetStatus());
    }

    [HttpPost("reset-scenario")]
    public IActionResult ResetScenario()
    {
        _requestState.Reset();
        return Ok(new
        {
            message = "Worker degradation scenario reset",
            riskyRequestCount = _requestState.RiskyRequestCount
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
        var settings = _requestState.Settings;
        var enabled = settings.Enabled;
        var startRequest = settings.StartRequest;
        var endRequest = settings.EndRequest;

        if (!enabled || requestNumber < startRequest || requestNumber > endRequest)
        {
            return (normalMinDelay, normalMaxDelay, normalErrorRate);
        }

        var minDelay = settings.MinDelay;
        var maxDelay = settings.MaxDelay;
        var errorRate = settings.ErrorRate;

        return (
            Math.Max(0, minDelay),
            Math.Max(minDelay + 1, maxDelay),
            Math.Clamp(errorRate, 0, 1));
    }
}

public sealed class WorkerRequestState
{
    private long _riskyRequestCount;
    private readonly object _settingsLock = new();
    private WorkerScenarioSettings _settings;

    public WorkerRequestState(IConfiguration configuration)
    {
        _settings = new WorkerScenarioSettings
        {
            Enabled = configuration.GetValue<bool>("WorkerDegradation:Enabled", false),
            StartRequest = configuration.GetValue<long>("WorkerDegradation:StartRequest", 101),
            EndRequest = configuration.GetValue<long>("WorkerDegradation:EndRequest", 200),
            MinDelay = configuration.GetValue<int>("WorkerDegradation:MinDelay", 800),
            MaxDelay = configuration.GetValue<int>("WorkerDegradation:MaxDelay", 1000),
            ErrorRate = configuration.GetValue<double>("WorkerDegradation:ErrorRate", 0.3)
        };
    }

    public long RiskyRequestCount => Interlocked.Read(ref _riskyRequestCount);

    public WorkerScenarioSettings Settings
    {
        get { lock (_settingsLock) return new WorkerScenarioSettings(_settings); }
    }

    public long NextRiskyRequestNumber() => Interlocked.Increment(ref _riskyRequestCount);

    public void Reset() => Interlocked.Exchange(ref _riskyRequestCount, 0);

    public void UpdateSettings(WorkerScenarioSettings settings)
    {
        lock (_settingsLock)
        {
            _settings = new WorkerScenarioSettings(settings);
        }
    }

    public WorkerScenarioStatus GetStatus()
    {
        var settings = Settings;
        var requestNumber = RiskyRequestCount;
        var phase = !settings.Enabled ? "Disabled" :
            requestNumber >= settings.StartRequest && requestNumber <= settings.EndRequest
                ? "Degraded" : requestNumber > settings.EndRequest ? "Recovered" : "Normal";
        return new WorkerScenarioStatus(settings, requestNumber, phase);
    }
}

public sealed class WorkerScenarioSettings
{
    public WorkerScenarioSettings() { }
    public WorkerScenarioSettings(WorkerScenarioSettings source)
    {
        Enabled = source.Enabled;
        StartRequest = source.StartRequest;
        EndRequest = source.EndRequest;
        MinDelay = source.MinDelay;
        MaxDelay = source.MaxDelay;
        ErrorRate = source.ErrorRate;
    }

    public bool Enabled { get; set; }
    public long StartRequest { get; set; } = 101;
    public long EndRequest { get; set; } = 200;
    public int MinDelay { get; set; } = 800;
    public int MaxDelay { get; set; } = 1000;
    public double ErrorRate { get; set; } = 0.3;
}

public sealed record WorkerScenarioStatus(
    WorkerScenarioSettings Settings,
    long RiskyRequestCount,
    string Phase);
