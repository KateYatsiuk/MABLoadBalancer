using System.Diagnostics;
using System.Net.Http.Json;
using MABLoadBalancer.Core.Models;
using MABLoadBalancer.Core.Strategies;

namespace MABLoadBalancer.Core.Services;

/// <summary>
/// Main service for load balancing
/// </summary>
public class LoadBalancerService
{
    private readonly List<WorkerNode> _workers = [];

    private readonly Dictionary<string, ILoadBalancingStrategy> _strategies = [];

    private readonly HttpClient _httpClient;

    private readonly object _lock = new();
    private readonly SemaphoreSlim _experimentLock = new(1, 1);

    public IReadOnlyList<WorkerNode> Workers => _workers.AsReadOnly();
    public IReadOnlyDictionary<string, ILoadBalancingStrategy> Strategies => _strategies;

    public LoadBalancerService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    /// <summary>
    /// Add worker to pool
    /// </summary>
    public void AddWorker(WorkerNode worker)
    {
        lock (_lock)
        {
            if (_workers.Any(w => w.Id == worker.Id))
                throw new InvalidOperationException($"Worker with ID {worker.Id} already exists");

            _workers.Add(worker);
        }
    }

    public void AddStrategy(string key, ILoadBalancingStrategy strategy)
    {
        lock (_lock)
        {
            _strategies[key] = strategy;
        }
    }

    /// <summary>
    /// Execute request with the chosen balancing strategy
    /// </summary>
    public async Task<RequestResult> ExecuteRequestAsync(
        string strategyKey,
        WorkerMode mode = WorkerMode.Simple)
    {
        if (!_strategies.TryGetValue(strategyKey, out var strategy))
            throw new ArgumentException($"Strategy '{strategyKey}' not found");

        WorkerNode selectedWorker;
        List<WorkerNode> workersCopy;

        lock (_lock)
        {
            workersCopy = [.. _workers];
        }

        // selectedWorker = strategy.SelectWorker(workersCopy);

        lock (_lock)
        {
            selectedWorker = strategy.SelectWorker([.. _workers]);
        }

        var path = GetPathByMode(mode);
        var stopwatch = Stopwatch.StartNew();
        RequestResult result;

        try
        {
            var url = $"{selectedWorker.Endpoint.TrimEnd('/')}{path}";
            var response = await _httpClient.GetAsync(url);
            stopwatch.Stop();

            if (response.IsSuccessStatusCode)
            {
                var responseData = await response.Content.ReadAsStringAsync();
                result = RequestResult.CreateSuccess(
                    selectedWorker.Id,
                    selectedWorker.Name,
                    stopwatch.Elapsed.TotalMilliseconds,
                    responseData
                );
            }
            else
            {
                result = RequestResult.CreateFailure(
                    selectedWorker.Id,
                    selectedWorker.Name,
                    $"HTTP {response.StatusCode}",
                    stopwatch.Elapsed.TotalMilliseconds
                );
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            result = RequestResult.CreateFailure(
                selectedWorker.Id,
                selectedWorker.Name,
                ex.Message,
                stopwatch.Elapsed.TotalMilliseconds
            );
        }

        lock (_lock)
        {
            strategy.HandleResult(selectedWorker, result);
        }

        return result;
    }

    /// <summary>
    /// Run a batch of requests for testing
    /// </summary>
    public async Task<List<RequestResult>> ExecuteBatchAsync(
        string strategyKey,
        int requestCount,
        int concurrency = 10,
        WorkerMode mode = WorkerMode.Simple)
    {
        var results = new List<RequestResult>();
        var semaphore = new SemaphoreSlim(concurrency);
        var tasks = new List<Task<RequestResult>>();

        for (int i = 0; i < requestCount; i++)
        {
            await semaphore.WaitAsync();

            var task = Task.Run(async () =>
            {
                try
                {
                    return await ExecuteRequestAsync(strategyKey, mode);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            tasks.Add(task);
        }

        var completedResults = await Task.WhenAll(tasks);
        results.AddRange(completedResults);

        return results;
    }

    /// <summary>
    /// Get strategy statistics
    /// </summary>
    public LoadBalancerStats GetStatistics(string strategyKey)
    {
        if (!_strategies.TryGetValue(strategyKey, out var strategy))
            throw new ArgumentException($"Strategy '{strategyKey}' not found");

        lock (_lock)
        {
            return strategy.GetStatistics(_workers.ToList());
        }
    }

    /// <summary>
    /// Compares all strategies
    /// </summary>
    public ComparisonStats CompareStrategies()
    {
        lock (_lock)
        {
            var comparison = new ComparisonStats();

            foreach (var kvp in _strategies)
            {
                var stats = kvp.Value.GetStatistics(_workers.ToList());
                comparison.AlgorithmStats[kvp.Key] = stats;
            }

            if (comparison.AlgorithmStats.Any())
            {
                var best = comparison.AlgorithmStats
                    .Where(s => s.Value.SuccessfulRequests > 0)
                    .OrderByDescending(s => s.Value.QualityScore)
                    .FirstOrDefault();

                comparison.BestAlgorithm = best.Key ?? "N/A";
                comparison.BestAverageLatency = best.Value?.AverageLatency ?? 0;
                comparison.BestQualityScore = best.Value?.QualityScore ?? 0;
            }

            return comparison;
        }
    }

    /// <summary>
    /// Resets statistics for all strategies and workers
    /// </summary>
    public void ResetAll()
    {
        lock (_lock)
        {
            foreach (var strategy in _strategies.Values)
            {
                strategy.Reset();
            }

            foreach (var worker in _workers)
            {
                worker.Reset();
            }
        }
    }

    public void ResetWorkers()
    {
        lock (_lock)
        {
            foreach (var worker in _workers)
            {
                worker.Reset();
            }
        }
    }

    public async Task<WorkerScenarioStatus> GetWorkerScenarioAsync(string workerId = "worker-1")
    {
        var worker = GetWorker(workerId);
        var status = await _httpClient.GetFromJsonAsync<WorkerScenarioStatus>(
            $"{worker.Endpoint.TrimEnd('/')}/api/worker/scenario");
        return status ?? throw new InvalidOperationException($"Worker '{workerId}' returned an empty scenario status.");
    }

    public async Task<WorkerScenarioStatus> UpdateWorkerScenarioAsync(
        WorkerScenarioSettings settings,
        string workerId = "worker-1")
    {
        var worker = GetWorker(workerId);
        using var response = await _httpClient.PutAsJsonAsync(
            $"{worker.Endpoint.TrimEnd('/')}/api/worker/scenario", settings);
        response.EnsureSuccessStatusCode();
        var status = await response.Content.ReadFromJsonAsync<WorkerScenarioStatus>();
        return status ?? throw new InvalidOperationException($"Worker '{workerId}' returned an empty scenario status.");
    }

    public async Task<IReadOnlyDictionary<string, bool>> ResetWorkerScenariosAsync()
    {
        var results = new Dictionary<string, bool>();
        List<WorkerNode> workersCopy;

        lock (_lock)
        {
            workersCopy = [.. _workers];
        }

        foreach (var worker in workersCopy)
        {
            try
            {
                using var response = await _httpClient.PostAsync(
                    $"{worker.Endpoint.TrimEnd('/')}/api/worker/reset-scenario",
                    content: null);
                results[worker.Id] = response.IsSuccessStatusCode;
            }
            catch
            {
                results[worker.Id] = false;
            }
        }

        return results;
    }

    public async Task<ExperimentReport> RunExperimentAsync(ExperimentRequest request)
    {
        ValidateExperimentRequest(request);
        await _experimentLock.WaitAsync();

        try
        {
            var report = new ExperimentReport
            {
                StartedAt = DateTime.UtcNow,
                Configuration = request
            };
            var strategies = Strategies.Keys.ToList();

            for (var repetition = 1; repetition <= request.Repetitions; repetition++)
            {
                foreach (var strategy in strategies)
                {
                    ResetAll();
                    var resetResults = await ResetWorkerScenariosAsync();
                    if (resetResults.Any(result => !result.Value))
                    {
                        throw new InvalidOperationException(
                            $"Could not reset the worker degradation scenario before repetition {repetition} and strategy '{strategy}'.");
                    }

                    await ExecuteBatchAsync(
                        strategy,
                        request.RequestsPerStrategy,
                        request.Concurrency,
                        request.Mode);

                    var stats = GetStatistics(strategy);
                    report.Samples.Add(new ExperimentSample
                    {
                        Repetition = repetition,
                        Strategy = strategy,
                        Mode = request.Mode,
                        Requests = stats.TotalRequests,
                        AverageLatency = stats.AverageLatency,
                        SuccessRate = stats.SuccessRate,
                        QualityScore = stats.QualityScore,
                        SuccessfulRequests = stats.SuccessfulRequests,
                        FailedRequests = stats.FailedRequests
                    });
                }
            }

            report.Summary = strategies
                .Select(strategy => CreateExperimentSummary(
                    strategy,
                    report.Samples.Where(sample => sample.Strategy == strategy).ToList()))
                .ToList();
            report.BestStrategy = report.Summary
                .OrderByDescending(summary => summary.QualityScore.Mean)
                .FirstOrDefault()?.Strategy ?? "N/A";
            report.CompletedAt = DateTime.UtcNow;
            return report;
        }
        finally
        {
            _experimentLock.Release();
        }
    }

    private static void ValidateExperimentRequest(ExperimentRequest request)
    {
        if (request.Repetitions < 1 || request.Repetitions > 100)
            throw new ArgumentOutOfRangeException(nameof(request.Repetitions), "Repetitions must be between 1 and 100.");
        if (request.RequestsPerStrategy < 1 || request.RequestsPerStrategy > 100_000)
            throw new ArgumentOutOfRangeException(nameof(request.RequestsPerStrategy), "Requests per strategy must be between 1 and 100000.");
        if (request.Concurrency < 1 || request.Concurrency > 1_000)
            throw new ArgumentOutOfRangeException(nameof(request.Concurrency), "Concurrency must be between 1 and 1000.");
    }

    private static ExperimentStrategySummary CreateExperimentSummary(
        string strategy,
        IReadOnlyList<ExperimentSample> samples)
    {
        return new ExperimentStrategySummary
        {
            Strategy = strategy,
            Samples = samples.Count,
            AverageLatency = Summarize(samples.Select(sample => sample.AverageLatency)),
            SuccessRate = Summarize(samples.Select(sample => sample.SuccessRate)),
            QualityScore = Summarize(samples.Select(sample => sample.QualityScore))
        };
    }

    private static ExperimentMetricSummary Summarize(IEnumerable<double> values)
    {
        var numbers = values.ToArray();
        if (numbers.Length == 0) return new();

        var mean = numbers.Average();
        var variance = numbers.Length > 1
            ? numbers.Sum(value => Math.Pow(value - mean, 2)) / (numbers.Length - 1)
            : 0;
        var standardDeviation = Math.Sqrt(variance);
        var criticalValue = numbers.Length switch
        {
            1 => 0,
            <= 5 => 2.776,
            <= 10 => 2.262,
            <= 20 => 2.093,
            < 30 => 2.045,
            _ => 1.96
        };

        return new ExperimentMetricSummary
        {
            Mean = mean,
            StandardDeviation = standardDeviation,
            ConfidenceInterval95 = criticalValue * standardDeviation / Math.Sqrt(numbers.Length)
        };
    }

    private WorkerNode GetWorker(string workerId)
    {
        lock (_lock)
        {
            return _workers.FirstOrDefault(worker => worker.Id == workerId)
                ?? throw new ArgumentException($"Worker '{workerId}' not found", nameof(workerId));
        }
    }

    public async Task PerformHealthCheckAsync()
    {
        var tasks = _workers.Select(async worker =>
        {
            try
            {
                var response = await _httpClient.GetAsync($"{worker.Endpoint}/health");
                worker.IsHealthy = response.IsSuccessStatusCode;
                worker.LastHealthCheck = DateTime.UtcNow;
            }
            catch
            {
                worker.IsHealthy = false;
                worker.LastHealthCheck = DateTime.UtcNow;
            }
        });

        await Task.WhenAll(tasks);
    }

    private static string GetPathByMode(WorkerMode mode)
    {
        return mode switch
        {
            WorkerMode.Simple => "/api/worker",
            WorkerMode.Risky => "/api/worker/risky",
            WorkerMode.Compute => "/api/worker/compute",
            _ => "/api/worker"
        };
    }
}