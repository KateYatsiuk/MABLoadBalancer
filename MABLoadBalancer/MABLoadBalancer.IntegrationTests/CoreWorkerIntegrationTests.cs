using MABLoadBalancer.Core.Models;
using MABLoadBalancer.Core.Services;
using MABLoadBalancer.Core.Strategies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MABLoadBalancer.IntegrationTests;

public sealed class CoreWorkerIntegrationTests
    : IClassFixture<WorkerWebApplicationFactory>
{
    private readonly WorkerWebApplicationFactory _factory;

    public CoreWorkerIntegrationTests(WorkerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ExecuteRequestAsync_UsesRealWorkerEndpointAndUpdatesStatistics()
    {
        using var httpClient = _factory.CreateClient();
        var service = CreateService(httpClient);

        var result = await service.ExecuteRequestAsync("round-robin");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("worker-integration", result.WorkerId);
        Assert.Contains("Integration Worker", result.ResponseData?.ToString());

        var statistics = service.GetStatistics("round-robin");
        Assert.Equal(1, statistics.TotalRequests);
        Assert.Equal(1, statistics.SuccessfulRequests);
        Assert.Equal(0, statistics.FailedRequests);
    }

    [Theory]
    [InlineData(WorkerMode.Simple, "Request processed by Integration Worker")]
    [InlineData(WorkerMode.Compute, "Compute task completed by Integration Worker")]
    public async Task ExecuteRequestAsync_UsesWorkerRouteForMode(
        WorkerMode mode,
        string expectedMessage)
    {
        using var httpClient = _factory.CreateClient();
        var service = CreateService(httpClient);

        var result = await service.ExecuteRequestAsync("round-robin", mode);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains(expectedMessage, result.ResponseData?.ToString());
    }

    [Fact]
    public async Task PerformHealthCheckAsync_UsesRealWorkerHealthEndpoint()
    {
        using var httpClient = _factory.CreateClient();
        var worker = new WorkerNode
        {
            Id = "worker-integration",
            Name = "Integration Worker",
            Endpoint = httpClient.BaseAddress!.ToString().TrimEnd('/'),
            IsHealthy = false
        };
        var service = new LoadBalancerService(httpClient);
        service.AddWorker(worker);

        await service.PerformHealthCheckAsync();

        Assert.True(worker.IsHealthy);
        Assert.NotEqual(default, worker.LastHealthCheck);
    }

    private static LoadBalancerService CreateService(HttpClient httpClient)
    {
        var service = new LoadBalancerService(httpClient);
        service.AddWorker(new WorkerNode
        {
            Id = "worker-integration",
            Name = "Integration Worker",
            Endpoint = httpClient.BaseAddress!.ToString().TrimEnd('/')
        });
        service.AddStrategy("round-robin", new RoundRobinStrategy());
        return service;
    }
}

public sealed class WorkerDegradationIntegrationTests
    : IClassFixture<DegradedWorkerWebApplicationFactory>
{
    private readonly DegradedWorkerWebApplicationFactory _factory;

    public WorkerDegradationIntegrationTests(DegradedWorkerWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RiskyEndpoint_UsesConfiguredDegradationInterval()
    {
        using var httpClient = _factory.CreateClient();

        var first = await httpClient.GetAsync("/api/worker/risky");
        var degradedFirst = await httpClient.GetAsync("/api/worker/risky");
        var degradedSecond = await httpClient.GetAsync("/api/worker/risky");
        var recovered = await httpClient.GetAsync("/api/worker/risky");

        Assert.True(first.IsSuccessStatusCode);
        Assert.False(degradedFirst.IsSuccessStatusCode);
        Assert.False(degradedSecond.IsSuccessStatusCode);
        Assert.True(recovered.IsSuccessStatusCode);
    }
}

public sealed class WorkerWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WorkerName"] = "Integration Worker",
                ["WorkerDelay:Min"] = "0",
                ["WorkerDelay:Max"] = "1"
            });
        });
    }
}

public sealed class DegradedWorkerWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WorkerName"] = "Degraded Integration Worker",
                ["WorkerDelay:Min"] = "0",
                ["WorkerDelay:Max"] = "1",
                ["WorkerDegradation:Enabled"] = "true",
                ["WorkerDegradation:StartRequest"] = "2",
                ["WorkerDegradation:EndRequest"] = "3",
                ["WorkerDegradation:MinDelay"] = "0",
                ["WorkerDegradation:MaxDelay"] = "1",
                ["WorkerDegradation:ErrorRate"] = "1"
            });
        });
    }
}
