namespace MABLoadBalancer.Workers.Models;

public class WorkerResponse
{
    public string WorkerName { get; set; } = string.Empty;

    public int ProcessingTimeMs { get; set; }

    public DateTime Timestamp { get; set; }

    public string Message { get; set; } = string.Empty;

    public object? Data { get; set; }
}
