namespace MABLoadBalancer.Core.Models;

public sealed class ExperimentRequest
{
    public int Repetitions { get; set; } = 10;
    public int RequestsPerStrategy { get; set; } = 300;
    public int Concurrency { get; set; } = 10;
    public WorkerMode Mode { get; set; } = WorkerMode.Risky;
}

public sealed class ExperimentSample
{
    public int Repetition { get; set; }
    public string Strategy { get; set; } = string.Empty;
    public WorkerMode Mode { get; set; }
    public int Requests { get; set; }
    public double AverageLatency { get; set; }
    public double SuccessRate { get; set; }
    public double QualityScore { get; set; }
    public int SuccessfulRequests { get; set; }
    public int FailedRequests { get; set; }
}

public sealed class ExperimentMetricSummary
{
    public double Mean { get; set; }
    public double StandardDeviation { get; set; }
    public double ConfidenceInterval95 { get; set; }
}

public sealed class ExperimentStrategySummary
{
    public string Strategy { get; set; } = string.Empty;
    public int Samples { get; set; }
    public ExperimentMetricSummary AverageLatency { get; set; } = new();
    public ExperimentMetricSummary SuccessRate { get; set; } = new();
    public ExperimentMetricSummary QualityScore { get; set; } = new();
}

public sealed class ExperimentReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    public ExperimentRequest Configuration { get; set; } = new();
    public List<ExperimentSample> Samples { get; set; } = [];
    public List<ExperimentStrategySummary> Summary { get; set; } = [];
    public string BestStrategy { get; set; } = string.Empty;
}
