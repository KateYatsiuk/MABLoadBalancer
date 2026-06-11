namespace MABLoadBalancer.Core.Models;

public class RequestResult
{
    public string RequestId { get; set; } = Guid.NewGuid().ToString();

    public string WorkerId { get; set; } = string.Empty;

    public string WorkerName { get; set; } = string.Empty;

    public bool Success { get; set; }

    public double LatencyMs { get; set; }

    public double Reward { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    public string? ErrorMessage { get; set; }

    public object? ResponseData { get; set; }

    /// <summary>
    /// Calculating reward based on latency
    /// Uses inverse latency: bettter time = bigger reward
    /// </summary>
    public static double CalculateReward(double latencyMs)
    {
        if (latencyMs <= 0) return 0;

        // Inverse latency, normalized
        // E.g. 100ms -> reward ≈ 10, 1000ms -> reward ≈ 1
        return 1000.0 / latencyMs;
    }

    public static RequestResult CreateSuccess(string workerId, string workerName, double latencyMs, object? responseData = null)
    {
        var reward = CalculateReward(latencyMs);
        return new RequestResult
        {
            WorkerId = workerId,
            WorkerName = workerName,
            Success = true,
            LatencyMs = latencyMs,
            Reward = reward,
            ResponseData = responseData
        };
    }

    public static RequestResult CreateFailure(string workerId, string workerName, string errorMessage, double latencyMs = 0)
    {
        return new RequestResult
        {
            WorkerId = workerId,
            WorkerName = workerName,
            Success = false,
            LatencyMs = latencyMs,
            Reward = 0,
            ErrorMessage = errorMessage
        };
    }
}