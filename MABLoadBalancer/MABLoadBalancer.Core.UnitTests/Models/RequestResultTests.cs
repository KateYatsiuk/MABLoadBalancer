using MABLoadBalancer.Core.Models;
using Xunit;

namespace MABLoadBalancer.Core.UnitTests.Models;

public class RequestResultTests
{
    [Fact]
    public void CalculateReward_ForZeroLatency_ReturnsZero()
    {
        Assert.Equal(0.0, RequestResult.CalculateReward(0));
    }

    [Fact]
    public void CalculateReward_ForNegativeLatency_ReturnsZero()
    {
        Assert.Equal(0.0, RequestResult.CalculateReward(-50));
    }

    [Theory]
    [InlineData(100,  10.0)]  // 1000/100 = 10
    [InlineData(200,   5.0)]  // 1000/200 = 5
    [InlineData(1000,  1.0)]  // 1000/1000 = 1
    public void CalculateReward_IsInverselyProportionalToLatency(double latencyMs, double expectedReward)
    {
        Assert.Equal(expectedReward, RequestResult.CalculateReward(latencyMs), precision: 5);
    }

    [Fact]
    public void CalculateReward_FasterLatency_ProducesHigherReward()
    {
        double fastReward = RequestResult.CalculateReward(100);
        double slowReward = RequestResult.CalculateReward(500);

        Assert.True(fastReward > slowReward);
    }

    [Fact]
    public void CreateSuccess_SetsAllFieldsCorrectly()
    {
        var result = RequestResult.CreateSuccess("w1", "Worker1", latencyMs: 100, responseData: "ok");

        Assert.True(result.Success);
        Assert.Equal("w1", result.WorkerId);
        Assert.Equal("Worker1", result.WorkerName);
        Assert.Equal(100, result.LatencyMs);
        Assert.Equal("ok", result.ResponseData);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public void CreateSuccess_ComputesRewardFromLatency()
    {
        var result = RequestResult.CreateSuccess("w1", "Worker1", latencyMs: 200);

        Assert.Equal(RequestResult.CalculateReward(200), result.Reward, precision: 5);
    }

    [Fact]
    public void CreateFailure_SetsAllFieldsCorrectly()
    {
        var result = RequestResult.CreateFailure("w1", "Worker1", "timeout", latencyMs: 30_000);

        Assert.False(result.Success);
        Assert.Equal("w1", result.WorkerId);
        Assert.Equal("Worker1", result.WorkerName);
        Assert.Equal("timeout", result.ErrorMessage);
        Assert.Equal(0, result.Reward);
    }
}
