using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.Core.Algorithms;

public interface IMabAlgorithm
{
    string Name { get; }

    /// <summary>
    /// Worker selection based on MAB
    /// </summary>
    /// <param name="workers">List of awailable workers</param>
    /// <returns>Selected worker</returns>
    WorkerNode SelectWorker(List<WorkerNode> workers);

    /// <summary>
    /// Statistics update after getting the result
    /// </summary>
    /// <param name="worker">Worker which created the request</param>
    /// <param name="result">Result</param>
    void UpdateStatistics(WorkerNode worker, RequestResult result);

    /// <summary>
    /// Reset algorithm statistics
    /// </summary>
    void Reset();
}