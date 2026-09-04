using MABLoadBalancer.Core.Algorithms;
using MABLoadBalancer.Core.Models;
using MABLoadBalancer.Core.Strategies;
using Xunit;

namespace MABLoadBalancer.Core.UnitTests.Strategies;

public class MabStrategyTests
{
    private static WorkerNode MakeWorker(string id, bool healthy = true) =>
        new() { Id = id, Name = id, Endpoint = $"http://{id}", IsHealthy = healthy };

    [Fact]
    public void SelectWorker_DelegatesToUnderlyingAlgorithm()
    {
        // EpsilonGreedy with ε=0 deterministically picks the highest-reward worker.
        var strategy = new MabStrategy(new EpsilonGreedyMab(epsilon: 0.0));
        var best  = new WorkerNode { Id = "best", IsHealthy = true, PullCount = 10, TotalReward = 100 };
        var worse = new WorkerNode { Id = "worse", IsHealthy = true, PullCount = 10, TotalReward = 10  };

        var selected = strategy.SelectWorker([best, worse]);

        Assert.Equal("best", selected.Id);
    }

    [Fact]
    public void SelectWorker_WithEmptyList_ThrowsArgumentException()
    {
        var strategy = new MabStrategy(new EpsilonGreedyMab());

        Assert.Throws<ArgumentException>(() => strategy.SelectWorker([]));
    }

    [Fact]
    public void HandleResult_OnSuccess_TracksCorrectAggregateStats()
    {
        var strategy = new MabStrategy(new EpsilonGreedyMab());
        var worker   = MakeWorker("w1");
        var result   = RequestResult.CreateSuccess("w1", "w1", latencyMs: 200);

        strategy.HandleResult(worker, result);

        var stats = strategy.GetStatistics([worker]);
        Assert.Equal(1, stats.TotalRequests);
        Assert.Equal(1, stats.SuccessfulRequests);
        Assert.Equal(0, stats.FailedRequests);
        Assert.Equal(200, stats.AverageLatency);
        Assert.True(stats.TotalReward > 0);
    }

    [Fact]
    public void HandleResult_OnFailure_TracksFailedRequests()
    {
        var strategy = new MabStrategy(new EpsilonGreedyMab());
        var worker   = MakeWorker("w1");
        var result   = RequestResult.CreateFailure("w1", "w1", "timeout");

        strategy.HandleResult(worker, result);

        var stats = strategy.GetStatistics([worker]);
        Assert.Equal(1, stats.TotalRequests);
        Assert.Equal(0, stats.SuccessfulRequests);
        Assert.Equal(1, stats.FailedRequests);
    }

    [Fact]
    public void HandleResult_UpdatesAlgorithmInternalState()
    {
        // After a success the algorithm's view of the worker should reflect it.
        // Verify by using ε=0 exploitation: the worker that received the success
        // will have a non-zero AverageReward and should always be preferred.
        var algorithm = new EpsilonGreedyMab(epsilon: 0.0);
        var strategy  = new MabStrategy(algorithm);
        var trained   = MakeWorker("trained");
        var untrained = MakeWorker("untrained");

        strategy.HandleResult(trained, RequestResult.CreateSuccess("trained", "trained", latencyMs: 100));

        var selected = strategy.SelectWorker([trained, untrained]);
        Assert.Equal("trained", selected.Id);
    }

    [Fact]
    public void GetStatistics_IncludesPerWorkerBreakdown()
    {
        var strategy = new MabStrategy(new EpsilonGreedyMab());
        var w1 = MakeWorker("w1");
        var w2 = MakeWorker("w2");

        strategy.HandleResult(w1, RequestResult.CreateSuccess("w1", "w1", latencyMs: 100));
        strategy.HandleResult(w2, RequestResult.CreateSuccess("w2", "w2", latencyMs: 200));

        var stats = strategy.GetStatistics([w1, w2]);

        Assert.True(stats.WorkerStatistics.ContainsKey("w1"));
        Assert.True(stats.WorkerStatistics.ContainsKey("w2"));
        Assert.Equal(1, stats.WorkerStatistics["w1"].SuccessCount);
        Assert.Equal(1, stats.WorkerStatistics["w2"].SuccessCount);
    }

    [Fact]
    public void GetStatistics_MinLatency_IsNotInfluencedByFailures()
    {
        var strategy = new MabStrategy(new EpsilonGreedyMab());
        var worker   = MakeWorker("w1");

        strategy.HandleResult(worker, RequestResult.CreateSuccess("w1", "w1", latencyMs: 300));
        strategy.HandleResult(worker, RequestResult.CreateFailure("w1", "w1", "err"));

        var stats = strategy.GetStatistics([worker]);
        // MinLatency should reflect only successful requests, not default double.MaxValue
        Assert.Equal(300, stats.MinLatency);
    }

    [Fact]
    public void Reset_ClearsAllStatsAndResetsAlgorithm()
    {
        var strategy = new MabStrategy(new EpsilonGreedyMab());
        var worker   = MakeWorker("w1");
        strategy.HandleResult(worker, RequestResult.CreateSuccess("w1", "w1", latencyMs: 100));

        strategy.Reset();

        var stats = strategy.GetStatistics([worker]);
        Assert.Equal(0, stats.TotalRequests);
        Assert.Equal(0, stats.SuccessfulRequests);
        Assert.Equal(0, stats.MinLatency);
        Assert.Empty(stats.WorkerStatistics);
    }
}
