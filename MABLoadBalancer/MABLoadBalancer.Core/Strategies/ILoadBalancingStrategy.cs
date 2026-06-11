using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.Core.Strategies;

/// <summary>
/// Interface for load balancing strategies
/// </summary>
public interface ILoadBalancingStrategy
{
    string Name { get; }

    /// <summary>
    /// Selecting a worker to process the request
    /// </summary>
    /// <param name="workers">List of available workers</param>
    /// <returns>Chosen worker</returns>
    WorkerNode SelectWorker(List<WorkerNode> workers);

    /// <summary>
    /// Handle results
    /// </summary>
    /// <param name="worker">Worker that handled request</param>
    /// <param name="result">Result</param>
    void HandleResult(WorkerNode worker, RequestResult result);

    LoadBalancerStats GetStatistics(List<WorkerNode> workers);

    /// <summary>
    /// Reset statistics
    /// </summary>
    void Reset();
}
