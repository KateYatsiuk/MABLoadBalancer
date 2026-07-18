using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.API.Models;

public class BatchResponse
{
    public int TotalRequests { get; set; }

    public int SuccessfulRequests { get; set; }

    public int FailedRequests { get; set; }

    public double AverageLatency { get; set; }

    public LoadBalancerStats Statistics { get; set; } = new();

    public List<RequestResult> Results { get; set; } = [];
}
