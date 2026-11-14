using System.Net;
using MABLoadBalancer.Core.Models;
using MABLoadBalancer.Core.Services;
using MABLoadBalancer.Core.Strategies;
using MABLoadBalancer.Core.UnitTests.Helpers;
using Xunit;

namespace MABLoadBalancer.Core.UnitTests.Services;

public class LoadBalancerServiceTests
{
    private static LoadBalancerService BuildService(
        HttpMessageHandler? handler = null,
        IEnumerable<WorkerNode>? workers = null,
        IEnumerable<(string key, ILoadBalancingStrategy strategy)>? strategies = null)
    {
        var httpClient = new HttpClient(handler ?? new FakeHttpMessageHandler());
        var service = new LoadBalancerService(httpClient);

        foreach (var w in workers ?? [new WorkerNode { Id = "w1", Name = "W1", Endpoint = "http://worker1" }])
            service.AddWorker(w);

        foreach (var (key, strat) in strategies ?? [("rr", new RoundRobinStrategy())])
            service.AddStrategy(key, strat);

        return service;
    }

    [Fact]
    public void AddWorker_WithDuplicateId_ThrowsInvalidOperationException()
    {
        var service = BuildService(workers: []);
        service.AddWorker(new WorkerNode { Id = "dup", Name = "Dup" });

        Assert.Throws<InvalidOperationException>(() =>
            service.AddWorker(new WorkerNode { Id = "dup", Name = "Dup" }));
    }

    [Fact]
    public async Task ExecuteRequestAsync_WithUnknownStrategy_ThrowsArgumentException()
    {
        var service = BuildService();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ExecuteRequestAsync("nonexistent"));
    }

    [Fact]
    public async Task ExecuteRequestAsync_OnHttpSuccess_ReturnsSuccessResult()
    {
        var service = BuildService(new FakeHttpMessageHandler(HttpStatusCode.OK, "response-body"));

        var result = await service.ExecuteRequestAsync("rr");

        Assert.True(result.Success);
        Assert.Equal("w1", result.WorkerId);
        Assert.True(result.LatencyMs >= 0);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteRequestAsync_OnHttpSuccess_UpdatesStrategyStats()
    {
        var service = BuildService(new FakeHttpMessageHandler(HttpStatusCode.OK));

        await service.ExecuteRequestAsync("rr");

        var stats = service.GetStatistics("rr");
        Assert.Equal(1, stats.TotalRequests);
        Assert.Equal(1, stats.SuccessfulRequests);
    }

    [Fact]
    public async Task ExecuteRequestAsync_OnHttpFailureStatus_ReturnsFailureResult()
    {
        var service = BuildService(new FakeHttpMessageHandler(HttpStatusCode.InternalServerError));

        var result = await service.ExecuteRequestAsync("rr");

        Assert.False(result.Success);
        Assert.Equal("w1", result.WorkerId);
        Assert.Contains("HTTP InternalServerError", result.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteRequestAsync_OnNetworkException_ReturnsFailureResult()
    {
        var throwingHandler = new FakeHttpMessageHandler(
            _ => throw new HttpRequestException("connection refused"));
        var service = BuildService(throwingHandler);

        var result = await service.ExecuteRequestAsync("rr");

        Assert.False(result.Success);
        Assert.Equal("w1", result.WorkerId);
        Assert.Contains("connection refused", result.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteRequestAsync_OnAnyFailure_StillUpdatesStrategyStats()
    {
        var service = BuildService(new FakeHttpMessageHandler(HttpStatusCode.ServiceUnavailable));

        await service.ExecuteRequestAsync("rr");

        var stats = service.GetStatistics("rr");
        Assert.Equal(1, stats.TotalRequests);
        Assert.Equal(0, stats.SuccessfulRequests);
        Assert.Equal(1, stats.FailedRequests);
    }

    [Fact]
    public void GetStatistics_WithUnknownStrategy_ThrowsArgumentException()
    {
        var service = BuildService();

        Assert.Throws<ArgumentException>(() => service.GetStatistics("nonexistent"));
    }

    [Fact]
    public async Task ResetWorkerScenarios_PostsResetRequestToWorkers()
    {
        var requests = new List<string>();
        var handler = new FakeHttpMessageHandler(request =>
        {
            requests.Add($"{request.Method} {request.RequestUri}");
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var service = BuildService(handler, workers:
        [
            new WorkerNode { Id = "w1", Name = "W1", Endpoint = "http://worker1" },
            new WorkerNode { Id = "w2", Name = "W2", Endpoint = "http://worker2" }
        ]);

        var results = await service.ResetWorkerScenariosAsync();

        Assert.Equal(2, results.Count);
        Assert.All(results.Values, Assert.True);
        Assert.Contains("POST http://worker1/api/worker/reset-scenario", requests);
        Assert.Contains("POST http://worker2/api/worker/reset-scenario", requests);
    }

    [Fact]
    public async Task PerformHealthCheckAsync_OnHealthyResponse_MarksWorkerHealthy()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1", Endpoint = "http://worker1", IsHealthy = false };
        var service = BuildService(
            new FakeHttpMessageHandler(HttpStatusCode.OK),
            workers: [worker]);

        await service.PerformHealthCheckAsync();

        Assert.True(worker.IsHealthy);
    }

    [Fact]
    public async Task PerformHealthCheckAsync_OnNetworkFailure_MarksWorkerUnhealthy()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1", Endpoint = "http://worker1", IsHealthy = true };
        var throwingHandler = new FakeHttpMessageHandler(
            _ => throw new HttpRequestException("unreachable"));
        var service = BuildService(throwingHandler, workers: [worker]);

        await service.PerformHealthCheckAsync();

        Assert.False(worker.IsHealthy);
    }

    [Fact]
    public async Task PerformHealthCheckAsync_OnNonSuccessStatus_MarksWorkerUnhealthy()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1", Endpoint = "http://worker1", IsHealthy = true };
        var service = BuildService(
            new FakeHttpMessageHandler(HttpStatusCode.ServiceUnavailable),
            workers: [worker]);

        await service.PerformHealthCheckAsync();

        Assert.False(worker.IsHealthy);
    }

    [Fact]
    public async Task ResetAll_ClearsStrategyStatsAndWorkerState()
    {
        var service = BuildService(new FakeHttpMessageHandler(HttpStatusCode.OK));
        await service.ExecuteRequestAsync("rr");

        service.ResetAll();

        var stats = service.GetStatistics("rr");
        Assert.Equal(0, stats.TotalRequests);
        Assert.Equal(0, service.Workers.Single().PullCount);
    }

    [Fact]
    public async Task ExecuteBatchAsync_ReturnsExpectedNumberOfResults()
    {
        var service = BuildService(new FakeHttpMessageHandler(HttpStatusCode.OK));

        var results = await service.ExecuteBatchAsync("rr", requestCount: 10, concurrency: 5);

        Assert.Equal(10, results.Count);
    }

    [Fact]
    public async Task ExecuteBatchAsync_WithAllSuccessfulResponses_AllResultsSucceed()
    {
        var service = BuildService(new FakeHttpMessageHandler(HttpStatusCode.OK));

        var results = await service.ExecuteBatchAsync("rr", requestCount: 20);

        Assert.All(results, r => Assert.True(r.Success));
    }

    [Fact]
    public void CompareStrategies_PrefersReliableStrategyWhenLatencyOnlyWouldPreferUnreliableOne()
    {
        var fastButUnreliable = new LoadBalancerStats
        {
            AlgorithmName = "Fast but unreliable",
            TotalRequests = 100,
            SuccessfulRequests = 30,
            FailedRequests = 70,
            AverageLatency = 50
        };
        var slowerButReliable = new LoadBalancerStats
        {
            AlgorithmName = "Slower but reliable",
            TotalRequests = 100,
            SuccessfulRequests = 99,
            FailedRequests = 1,
            AverageLatency = 100
        };

        var service = BuildService(
            strategies:
            [
                ("fast", new StaticStatsStrategy(fastButUnreliable)),
                ("reliable", new StaticStatsStrategy(slowerButReliable))
            ]);

        var comparison = service.CompareStrategies();

        Assert.Equal("reliable", comparison.BestAlgorithm);
        Assert.Equal(slowerButReliable.QualityScore, comparison.BestQualityScore);
    }

    private sealed class StaticStatsStrategy(LoadBalancerStats statistics) : ILoadBalancingStrategy
    {
        public string Name => statistics.AlgorithmName;

        public WorkerNode SelectWorker(List<WorkerNode> workers) => workers[0];

        public void HandleResult(WorkerNode worker, RequestResult result)
        {
        }

        public LoadBalancerStats GetStatistics(List<WorkerNode> workers) => statistics;

        public void Reset()
        {
        }
    }
}
