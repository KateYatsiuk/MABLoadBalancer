namespace MABLoadBalancer.Core.Models;

public sealed class WorkerScenarioSettings
{
    public bool Enabled { get; set; }
    public long StartRequest { get; set; } = 101;
    public long EndRequest { get; set; } = 200;
    public int MinDelay { get; set; } = 800;
    public int MaxDelay { get; set; } = 1000;
    public double ErrorRate { get; set; } = 0.3;
}

public sealed class WorkerScenarioStatus
{
    public WorkerScenarioSettings Settings { get; set; } = new();
    public long RiskyRequestCount { get; set; }
    public string Phase { get; set; } = string.Empty;
}
