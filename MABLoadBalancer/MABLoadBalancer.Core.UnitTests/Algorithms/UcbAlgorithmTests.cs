using MABLoadBalancer.Core.Algorithms;
using MABLoadBalancer.Core.Models;
using Xunit;

namespace MABLoadBalancer.Core.UnitTests.Algorithms;

public class UcbAlgorithmTests
{
    [Fact]
    public void SelectWorker_WithEmptyList_ThrowsArgumentException()
    {
        var algorithm = new UcbAlgorithm();

        Assert.Throws<ArgumentException>(() => algorithm.SelectWorker([]));
    }

    [Fact]
    public void SelectWorker_ExploresEveryWorkerBeforeExploiting()
    {
        var algorithm = new UcbAlgorithm();
        var workers = new List<WorkerNode>
        {
            new() { Id = "w1", Name = "W1", IsHealthy = true },
            new() { Id = "w2", Name = "W2", IsHealthy = true },
            new() { Id = "w3", Name = "W3", IsHealthy = true },
        };

        var selectedIds = new HashSet<string>();
        for (int i = 0; i < workers.Count; i++)
        {
            var selected = algorithm.SelectWorker(workers);
            selectedIds.Add(selected.Id);
            algorithm.UpdateStatistics(selected, RequestResult.CreateSuccess(selected.Id, selected.Name, latencyMs: 100));
        }

        Assert.Equal(workers.Count, selectedIds.Count);
    }

    [Fact]
    public void SelectWorker_AfterExploration_FavorsWorkerWithHigherReward()
    {
        var algorithm = new UcbAlgorithm(explorationFactor: 0.01); // near-zero exploration bonus
        var highReward = new WorkerNode { Id = "high", Name = "High", IsHealthy = true };
        var lowReward  = new WorkerNode { Id = "low",  Name = "Low",  IsHealthy = true };
        var workers = new List<WorkerNode> { highReward, lowReward };

        // Explore both once with very different rewards
        algorithm.SelectWorker(workers);
        algorithm.UpdateStatistics(highReward, RequestResult.CreateSuccess("high", "High", latencyMs: 50));

        algorithm.SelectWorker(workers);
        algorithm.UpdateStatistics(lowReward, RequestResult.CreateSuccess("low", "Low", latencyMs: 900));

        // With a tiny exploration factor the UCB value is dominated by AverageReward
        int highCount = 0;
        for (int i = 0; i < 20; i++)
        {
            var selected = algorithm.SelectWorker(workers);
            if (selected.Id == "high") highCount++;
            algorithm.UpdateStatistics(selected, RequestResult.CreateSuccess(selected.Id, selected.Name, latencyMs: 50));
        }

        Assert.True(highCount > 15, $"Expected high-reward worker to dominate, selected {highCount}/20 times");
    }

    [Fact]
    public void SelectWorker_NeverSelectsUnhealthyWorker_WhenHealthyAlternativeExists()
    {
        var algorithm = new UcbAlgorithm();
        var healthy   = new WorkerNode { Id = "healthy",   IsHealthy = true  };
        var unhealthy = new WorkerNode { Id = "unhealthy", IsHealthy = false };
        var workers   = new List<WorkerNode> { healthy, unhealthy };

        for (int i = 0; i < 20; i++)
        {
            var selected = algorithm.SelectWorker(workers);
            Assert.Equal("healthy", selected.Id);
            algorithm.UpdateStatistics(selected, RequestResult.CreateSuccess(selected.Id, selected.Name, latencyMs: 100));
        }
    }

    [Fact]
    public void SelectWorker_WhenAllWorkersUnhealthy_FallsBackToFullList()
    {
        var algorithm = new UcbAlgorithm();
        var workers = new List<WorkerNode>
        {
            new() { Id = "w1", IsHealthy = false },
            new() { Id = "w2", IsHealthy = false },
        };

        var selected = algorithm.SelectWorker(workers);

        Assert.Contains(selected, workers);
    }

    [Fact]
    public void Reset_RestartsExplorationPhase()
    {
        var algorithm = new UcbAlgorithm();
        var workers = new List<WorkerNode>
        {
            new() { Id = "w1", Name = "W1", IsHealthy = true },
            new() { Id = "w2", Name = "W2", IsHealthy = true },
        };

        // Explore both workers
        foreach (var w in workers)
        {
            var s = algorithm.SelectWorker(workers);
            algorithm.UpdateStatistics(s, RequestResult.CreateSuccess(s.Id, s.Name, latencyMs: 100));
        }

        algorithm.Reset();

        // After reset, _totalPulls is 0 again, but worker PullCounts haven't changed.
        // UCB re-enters the unexplored branch only when workers also have PullCount=0.
        // Reset workers too to verify fresh-start exploration.
        workers.ForEach(w => w.Reset());

        var explored = new HashSet<string>();
        foreach (var w in workers)
        {
            var s = algorithm.SelectWorker(workers);
            explored.Add(s.Id);
            algorithm.UpdateStatistics(s, RequestResult.CreateSuccess(s.Id, s.Name, latencyMs: 100));
        }

        Assert.Equal(workers.Count, explored.Count);
    }
}
