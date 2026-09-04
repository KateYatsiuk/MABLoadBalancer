using MABLoadBalancer.Core.Models;
using Xunit;

namespace MABLoadBalancer.Core.UnitTests.Models;

public class WorkerNodeTests
{
    [Fact]
    public void AverageReward_WhenNoPulls_ReturnsZero()
    {
        var worker = new WorkerNode();

        Assert.Equal(0.0, worker.AverageReward);
    }

    [Fact]
    public void AverageReward_AfterRecordSuccess_IsCorrect()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1" };

        worker.RecordSuccess(latency: 100, reward: 6);
        worker.RecordSuccess(latency: 200, reward: 4);

        Assert.Equal(5.0, worker.AverageReward); // (6+4) / 2
    }

    [Fact]
    public void SuccessRate_WhenNoRequests_ReturnsZero()
    {
        var worker = new WorkerNode();

        Assert.Equal(0.0, worker.SuccessRate);
    }

    [Fact]
    public void SuccessRate_AfterMixedResults_IsCorrect()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1" };
        worker.RecordSuccess(100, 1);
        worker.RecordSuccess(100, 1);
        worker.RecordSuccess(100, 1);
        worker.RecordFailure();

        Assert.Equal(0.75, worker.SuccessRate); // 3 / (3+1)
    }

    [Fact]
    public void RecordFailure_BelowThreshold_WorkerRemainsHealthy()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1" };

        for (int i = 0; i < 9; i++)
            worker.RecordFailure();

        Assert.True(worker.IsHealthy);
    }

    [Fact]
    public void RecordFailure_AtThreshold_MarksWorkerUnhealthy()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1" };

        for (int i = 0; i < 10; i++)
            worker.RecordFailure();

        Assert.False(worker.IsHealthy);
    }

    [Fact]
    public void RecordFailure_IncrementsPullCountAndFailureCount()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1" };

        worker.RecordFailure();

        Assert.Equal(1, worker.PullCount);
        Assert.Equal(1, worker.FailureCount);
    }

    [Fact]
    public void AverageLatency_ReflectsAllRecordedLatencies()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1" };

        worker.RecordSuccess(100, 1);
        worker.RecordSuccess(200, 1);

        Assert.Equal(150.0, worker.AverageLatency);
    }

    [Fact]
    public void RecordLatency_AfterExceedingMaxHistory_DropOldestEntry()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1" };

        // Fill window to capacity with value 100
        for (int i = 0; i < 100; i++)
            worker.RecordSuccess(100, 1);

        // Add 101st entry with a distinct value — oldest (100) should be evicted
        worker.RecordSuccess(200, 1);

        // Window now holds 99×100 + 1×200 = 10100 over 100 entries → avg 101
        Assert.Equal(101.0, worker.AverageLatency);
    }

    [Fact]
    public void Reset_ClearsAllStateAndRestoresDefaults()
    {
        var worker = new WorkerNode { Id = "w1", Name = "W1" };
        worker.RecordSuccess(500, 10);
        worker.RecordFailure();

        worker.Reset();

        Assert.Equal(0, worker.PullCount);
        Assert.Equal(0, worker.SuccessCount);
        Assert.Equal(0, worker.FailureCount);
        Assert.Equal(0.0, worker.TotalReward);
        Assert.Equal(0.0, worker.AverageLatency);
        Assert.True(worker.IsHealthy);
    }
}
