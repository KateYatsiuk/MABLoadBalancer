using MABLoadBalancer.Core.Models;
using MABLoadBalancer.Core.Strategies;
using Xunit;

namespace MABLoadBalancer.Core.UnitTests.Strategies;

public class RoundRobinStrategyTests
{
    private static WorkerNode MakeWorker(string id, bool healthy = true) =>
        new() { Id = id, Name = id, Endpoint = $"http://{id}", IsHealthy = healthy };

    [Fact]
    public void SelectWorker_CyclesThroughWorkersInOrder()
    {
        var strategy = new RoundRobinStrategy();
        var w1 = MakeWorker("w1");
        var w2 = MakeWorker("w2");
        var w3 = MakeWorker("w3");
        var workers = new List<WorkerNode> { w1, w2, w3 };

        Assert.Equal("w1", strategy.SelectWorker(workers).Id);
        Assert.Equal("w2", strategy.SelectWorker(workers).Id);
        Assert.Equal("w3", strategy.SelectWorker(workers).Id);
        Assert.Equal("w1", strategy.SelectWorker(workers).Id); // wraps around
    }

    [Fact]
    public void SelectWorker_SkipsUnhealthyWorkers()
    {
        var strategy = new RoundRobinStrategy();
        var healthy   = MakeWorker("healthy");
        var unhealthy = MakeWorker("unhealthy", healthy: false);
        var workers   = new List<WorkerNode> { healthy, unhealthy };

        for (int i = 0; i < 10; i++)
            Assert.Equal("healthy", strategy.SelectWorker(workers).Id);
    }

    [Fact]
    public void SelectWorker_WhenAllWorkersUnhealthy_FallsBackToFullList()
    {
        var strategy = new RoundRobinStrategy();
        var workers  = new List<WorkerNode>
        {
            MakeWorker("w1", healthy: false),
            MakeWorker("w2", healthy: false),
        };

        var selected = strategy.SelectWorker(workers);

        Assert.Contains(selected, workers);
    }

    [Fact]
    public void SelectWorker_WithEmptyList_ThrowsArgumentException()
    {
        var strategy = new RoundRobinStrategy();

        Assert.Throws<ArgumentException>(() => strategy.SelectWorker([]));
    }

    [Fact]
    public void HandleResult_OnSuccess_TracksPerWorkerStats()
    {
        var strategy = new RoundRobinStrategy();
        var worker   = MakeWorker("w1");
        var result   = RequestResult.CreateSuccess("w1", "w1", latencyMs: 150);

        strategy.HandleResult(worker, result);

        var stats = strategy.GetStatistics([worker]);
        Assert.Equal(1, stats.TotalRequests);
        Assert.Equal(1, stats.SuccessfulRequests);
        Assert.Equal(0, stats.FailedRequests);
        Assert.Equal(150, stats.AverageLatency);
        Assert.True(stats.WorkerStatistics.ContainsKey("w1"));
        Assert.Equal(1, stats.WorkerStatistics["w1"].SuccessCount);
    }

    [Fact]
    public void HandleResult_OnFailure_TracksFailedRequests()
    {
        var strategy = new RoundRobinStrategy();
        var worker   = MakeWorker("w1");
        var result   = RequestResult.CreateFailure("w1", "w1", "err");

        strategy.HandleResult(worker, result);

        var stats = strategy.GetStatistics([worker]);
        Assert.Equal(1, stats.TotalRequests);
        Assert.Equal(0, stats.SuccessfulRequests);
        Assert.Equal(1, stats.FailedRequests);
    }

    [Fact]
    public void GetStatistics_SelectionPercentage_SumsToOneHundred()
    {
        var strategy = new RoundRobinStrategy();
        var w1 = MakeWorker("w1");
        var w2 = MakeWorker("w2");
        var workers = new List<WorkerNode> { w1, w2 };

        // 3 requests to w1, 1 to w2
        var result = RequestResult.CreateSuccess("w1", "w1", latencyMs: 100);
        strategy.HandleResult(w1, result);
        strategy.HandleResult(w1, result);
        strategy.HandleResult(w1, result);
        strategy.HandleResult(w2, RequestResult.CreateSuccess("w2", "w2", latencyMs: 100));

        var stats = strategy.GetStatistics(workers);
        double total = stats.WorkerStatistics.Values.Sum(s => s.SelectionPercentage);
        Assert.Equal(100.0, total, precision: 5);
    }

    [Fact]
    public void Reset_ClearsStatsAndRestartsRotation()
    {
        var strategy = new RoundRobinStrategy();
        var w1 = MakeWorker("w1");
        var w2 = MakeWorker("w2");
        var workers = new List<WorkerNode> { w1, w2 };

        // Advance to w2
        strategy.SelectWorker(workers);
        strategy.HandleResult(w1, RequestResult.CreateSuccess("w1", "w1", latencyMs: 100));

        strategy.Reset();

        // After reset the cycle should restart from the first worker
        var selected = strategy.SelectWorker(workers);
        Assert.Equal("w1", selected.Id);

        var stats = strategy.GetStatistics(workers);
        Assert.Equal(0, stats.TotalRequests);
    }
}
