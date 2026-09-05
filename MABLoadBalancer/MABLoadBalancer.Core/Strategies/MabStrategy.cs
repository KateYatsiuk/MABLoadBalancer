using MABLoadBalancer.Core.Algorithms;
using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.Core.Strategies;

/// <summary>
/// Multi-Armed Bandit balancing strategy
/// </summary>
public class MabStrategy : ILoadBalancingStrategy
{
    private readonly IMabAlgorithm _algorithm;

    private readonly object _lock = new();

    private int _totalRequests = 0;

    private int _successfulRequests = 0;

    private int _failedRequests = 0;

    private double _totalLatency = 0;

    private double _totalReward = 0;

    private double _minLatency = double.MaxValue;

    private double _maxLatency = 0;

    private readonly DateTime _startTime = DateTime.UtcNow;

    private readonly Dictionary<string, WorkerStats> _workerStats = new();
    public string Name => $"MAB-{_algorithm.Name}";

    public MabStrategy(IMabAlgorithm algorithm)
    {
        _algorithm = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
    }

    public WorkerNode SelectWorker(List<WorkerNode> workers)
    {
        if (workers == null || workers.Count == 0)
            throw new ArgumentException("Workers list cannot be empty");

        lock (_lock)
        {
            return _algorithm.SelectWorker(workers);
        }
    }

    public void HandleResult(WorkerNode worker, RequestResult result)
    {
        lock (_lock)
        {
            _totalRequests++;

            if (!_workerStats.TryGetValue(worker.Id, out var stats))
            {
                stats = new WorkerStats
                {
                    WorkerId = worker.Id,
                    WorkerName = worker.Name
                };

                _workerStats[worker.Id] = stats;
            }

            stats.RequestCount++;

            if (result.Success)
            {
                _successfulRequests++;

                _totalLatency += result.LatencyMs;
                _totalReward += result.Reward;

                _minLatency = Math.Min(_minLatency, result.LatencyMs);
                _maxLatency = Math.Max(_maxLatency, result.LatencyMs);

                stats.SuccessCount++;
                stats.TotalReward += result.Reward;

                stats.AverageLatency =
                    ((stats.AverageLatency * (stats.SuccessCount - 1))
                    + result.LatencyMs)
                    / stats.SuccessCount;

                stats.AverageReward =
                    stats.TotalReward / stats.SuccessCount;
            }
            else
            {
                _failedRequests++;
                stats.FailureCount++;
            }

            //stats.SelectionPercentage =
            //    _totalRequests > 0
            //        ? (double)stats.RequestCount / _totalRequests * 100
            //        : 0;

            foreach (var workerStat in _workerStats.Values)
            {
                workerStat.SelectionPercentage =
                    _totalRequests > 0
                        ? (double)workerStat.RequestCount / _totalRequests * 100
                        : 0;
            }

            stats.IsHealthy = worker.IsHealthy;

            _algorithm.UpdateStatistics(worker, result);
        }
    }

    public LoadBalancerStats GetStatistics(List<WorkerNode> workers)
    {
        lock (_lock)
        {
            return new LoadBalancerStats
            {
                AlgorithmName = Name,
                TotalRequests = _totalRequests,
                SuccessfulRequests = _successfulRequests,
                FailedRequests = _failedRequests,
                AverageLatency = _successfulRequests > 0
                    ? _totalLatency / _successfulRequests
                    : 0,
                MinLatency = _minLatency == double.MaxValue ? 0 : _minLatency,
                MaxLatency = _maxLatency,
                StartTime = _startTime,
                TotalReward = _totalReward,
                AverageReward = _successfulRequests > 0 ? _totalReward / _successfulRequests : 0,
                LastUpdateTime = DateTime.UtcNow,

                WorkerStatistics = _workerStats.ToDictionary(
                    x => x.Key,
                    x => new WorkerStats
                    {
                        WorkerId = x.Value.WorkerId,
                        WorkerName = x.Value.WorkerName,
                        RequestCount = x.Value.RequestCount,
                        SuccessCount = x.Value.SuccessCount,
                        FailureCount = x.Value.FailureCount,
                        AverageLatency = x.Value.AverageLatency,
                        AverageReward = x.Value.AverageReward,
                        TotalReward = x.Value.TotalReward,
                        SelectionPercentage = _totalRequests > 0
                            ? (double)x.Value.RequestCount / _totalRequests * 100
                            : 0,
                        IsHealthy = workers.FirstOrDefault(w => w.Id == x.Key)?.IsHealthy
                                    ?? x.Value.IsHealthy
                    })
            };
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _totalRequests = 0;
            _successfulRequests = 0;
            _failedRequests = 0;
            _totalLatency = 0;
            _totalReward = 0;
            _minLatency = double.MaxValue;
            _maxLatency = 0;
            _algorithm.Reset();
            _workerStats.Clear();
        }
    }
}