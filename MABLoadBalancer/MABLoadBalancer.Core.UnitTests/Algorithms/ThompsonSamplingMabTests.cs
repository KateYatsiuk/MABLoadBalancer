using MABLoadBalancer.Core.Algorithms;
using MABLoadBalancer.Core.Models;
using Xunit;

namespace MABLoadBalancer.Core.UnitTests.Algorithms;

public class ThompsonSamplingMabTests
{
    [Fact]
    public void SelectWorker_WithEmptyList_ThrowsArgumentException()
    {
        var algorithm = new ThompsonSamplingMab();

        Assert.Throws<ArgumentException>(() => algorithm.SelectWorker([]));
    }

    [Fact]
    public void SelectWorker_WithPreviouslyUnseenWorker_DoesNotThrow()
    {
        var algorithm = new ThompsonSamplingMab();
        var worker = new WorkerNode { Id = "new", Name = "New", IsHealthy = true };

        // No exception expected — distributions should be lazily initialised
        var selected = algorithm.SelectWorker([worker]);

        Assert.Equal("new", selected.Id);
    }

    [Fact]
    public void UpdateStatistics_OnSuccess_IncreasesAlphaRelativeToBeta()
    {
        // After a high-reward success the Alpha parameter should grow more than Beta.
        // We verify this indirectly: after many successes for one worker vs. many failures
        // for another, the first is almost always sampled higher.
        var algorithm = new ThompsonSamplingMab();
        var good = new WorkerNode { Id = "good", Name = "Good", IsHealthy = true };
        var bad  = new WorkerNode { Id = "bad",  Name = "Bad",  IsHealthy = true };

        var goodResult = RequestResult.CreateSuccess("good", "Good", latencyMs: 100); // reward ≈ 10
        var badResult  = RequestResult.CreateFailure("bad", "Bad", "err");

        for (int i = 0; i < 40; i++)
        {
            algorithm.UpdateStatistics(good, goodResult);
            algorithm.UpdateStatistics(bad, badResult);
        }

        int goodSelected = 0;
        for (int i = 0; i < 500; i++)
            if (algorithm.SelectWorker([good, bad]).Id == "good")
                goodSelected++;

        // With strongly separated Beta distributions the good worker should
        // be selected the vast majority of the time (>95 %)
        Assert.True(goodSelected > 475,
            $"Expected good worker to be selected >95% of time, got {goodSelected}/500");
    }

    [Fact]
    public void UpdateStatistics_OnFailure_IncreasesBetaAndCallsRecordFailure()
    {
        var algorithm = new ThompsonSamplingMab();
        var worker = new WorkerNode { Id = "w1", Name = "W1", IsHealthy = true };
        var result = RequestResult.CreateFailure("w1", "W1", "error");

        algorithm.UpdateStatistics(worker, result);

        Assert.Equal(1, worker.FailureCount);
    }

    [Fact]
    public void UpdateStatistics_OnSuccess_CallsRecordSuccess()
    {
        var algorithm = new ThompsonSamplingMab();
        var worker = new WorkerNode { Id = "w1", Name = "W1", IsHealthy = true };
        var result = RequestResult.CreateSuccess("w1", "W1", latencyMs: 200);

        algorithm.UpdateStatistics(worker, result);

        Assert.Equal(1, worker.SuccessCount);
        Assert.Equal(1, worker.PullCount);
    }

    [Fact]
    public void SelectWorker_NeverSelectsUnhealthyWorker_WhenHealthyAlternativeExists()
    {
        var algorithm  = new ThompsonSamplingMab();
        var healthy    = new WorkerNode { Id = "healthy",   IsHealthy = true  };
        var unhealthy  = new WorkerNode { Id = "unhealthy", IsHealthy = false };
        var workers    = new List<WorkerNode> { healthy, unhealthy };

        for (int i = 0; i < 50; i++)
            Assert.Equal("healthy", algorithm.SelectWorker(workers).Id);
    }

    [Fact]
    public void Reset_ClearsDistributions_TreatsWorkerAsNew()
    {
        var algorithm = new ThompsonSamplingMab();
        var worker = new WorkerNode { Id = "w1", Name = "W1", IsHealthy = true };

        // Train toward a strong belief
        var success = RequestResult.CreateSuccess("w1", "W1", latencyMs: 100);
        for (int i = 0; i < 50; i++)
            algorithm.UpdateStatistics(worker, success);

        algorithm.Reset();

        // After reset the distribution for "w1" no longer exists;
        // SelectWorker must re-initialise it without throwing.
        var selected = algorithm.SelectWorker([worker]);
        Assert.Equal("w1", selected.Id);
    }
}
