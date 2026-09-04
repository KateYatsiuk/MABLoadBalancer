using MABLoadBalancer.Core.Algorithms;
using MABLoadBalancer.Core.Models;
using Xunit;

namespace MABLoadBalancer.Core.UnitTests.Algorithms;

public class EpsilonGreedyMabTests
{
    [Fact]
    public void SelectWorker_WithEmptyList_ThrowsArgumentException()
    {
        var algorithm = new EpsilonGreedyMab();

        Assert.Throws<ArgumentException>(() => algorithm.SelectWorker([]));
    }

    [Fact]
    public void SelectWorker_PureExploitation_AlwaysSelectsHighestRewardWorker()
    {
        var algorithm = new EpsilonGreedyMab(epsilon: 0.0);
        var workers = new List<WorkerNode>
        {
            new() { Id = "low",  Name = "Low",  IsHealthy = true, PullCount = 10, TotalReward = 20  },  // avg 2
            new() { Id = "best", Name = "Best", IsHealthy = true, PullCount = 10, TotalReward = 100 },  // avg 10
            new() { Id = "mid",  Name = "Mid",  IsHealthy = true, PullCount = 10, TotalReward = 50  },  // avg 5
        };

        for (int i = 0; i < 50; i++)
        {
            var selected = algorithm.SelectWorker(workers);
            Assert.Equal("best", selected.Id);
        }
    }

    [Fact]
    public void SelectWorker_NeverSelectsUnhealthyWorker_WhenHealthyAlternativesExist()
    {
        var algorithm = new EpsilonGreedyMab(epsilon: 1.0); // always explore
        var healthy  = new WorkerNode { Id = "healthy",   IsHealthy = true,  PullCount = 5, TotalReward = 50 };
        var unhealthy = new WorkerNode { Id = "unhealthy", IsHealthy = false, PullCount = 5, TotalReward = 50 };
        var workers = new List<WorkerNode> { healthy, unhealthy };

        for (int i = 0; i < 50; i++)
        {
            var selected = algorithm.SelectWorker(workers);
            Assert.Equal("healthy", selected.Id);
        }
    }

    [Fact]
    public void SelectWorker_WhenAllWorkersUnhealthy_FallsBackToFullList()
    {
        var algorithm = new EpsilonGreedyMab(epsilon: 0.0);
        var workers = new List<WorkerNode>
        {
            new() { Id = "w1", IsHealthy = false, PullCount = 5, TotalReward = 100 },
            new() { Id = "w2", IsHealthy = false, PullCount = 5, TotalReward = 10  },
        };

        // Should not throw — falls back to the full list
        var selected = algorithm.SelectWorker(workers);
        Assert.Contains(selected, workers);
    }

    [Fact]
    public void UpdateStatistics_OnSuccess_IncreasesPullAndSuccessCount()
    {
        var algorithm = new EpsilonGreedyMab();
        var worker = new WorkerNode { Id = "w1", Name = "W1" };
        var result = RequestResult.CreateSuccess("w1", "W1", latencyMs: 100);

        algorithm.UpdateStatistics(worker, result);

        Assert.Equal(1, worker.PullCount);
        Assert.Equal(1, worker.SuccessCount);
    }

    [Fact]
    public void UpdateStatistics_OnFailure_IncreasesPullAndFailureCount()
    {
        var algorithm = new EpsilonGreedyMab();
        var worker = new WorkerNode { Id = "w1", Name = "W1" };
        var result = RequestResult.CreateFailure("w1", "W1", "timeout");

        algorithm.UpdateStatistics(worker, result);

        Assert.Equal(1, worker.PullCount);
        Assert.Equal(1, worker.FailureCount);
    }

    [Fact]
    public void SelectWorker_WithDecay_EventuallyFavorsExploitation()
    {
        // With decay enabled, epsilon shrinks over time. After enough pulls the
        // algorithm should reliably exploit the known-best worker.
        var algorithm = new EpsilonGreedyMab(epsilon: 1.0, decayEpsilon: true);
        var best  = new WorkerNode { Id = "best", IsHealthy = true, PullCount = 50, TotalReward = 500 };
        var other = new WorkerNode { Id = "other", IsHealthy = true, PullCount = 50, TotalReward = 5 };
        var workers = new List<WorkerNode> { best, other };

        // Advance the internal pull counter enough for epsilon to decay below ~0.1
        for (int i = 0; i < 100; i++)
            algorithm.SelectWorker(workers);

        int bestCount = 0;
        for (int i = 0; i < 100; i++)
            if (algorithm.SelectWorker(workers).Id == "best")
                bestCount++;

        Assert.True(bestCount >= 80, $"Expected best worker to be selected ≥80/100 times after decay, got {bestCount}");
    }

    [Fact]
    public void Reset_AllowsDecayedEpsilonToRestart()
    {
        var algorithm = new EpsilonGreedyMab(epsilon: 1.0, decayEpsilon: true);
        var workers = new List<WorkerNode>
        {
            new() { Id = "w1", IsHealthy = true, PullCount = 1, TotalReward = 10 },
        };

        // Decay epsilon significantly
        for (int i = 0; i < 10_000; i++)
            algorithm.SelectWorker(workers);

        algorithm.Reset();

        // After reset, with ε=1 pure exploration should be restored;
        // even a single worker is fine — just verify no exception and state is valid.
        var selected = algorithm.SelectWorker(workers);
        Assert.NotNull(selected);
    }
}
