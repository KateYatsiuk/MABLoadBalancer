using MABLoadBalancer.Core.Models;
using MABLoadBalancer.Core.Services;
using MABLoadBalancer.Core.Strategies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Json;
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
    public async Task ResetScenario_RestartsDegradationInterval()
    {
        using var httpClient = _factory.CreateClient();

        var first = await httpClient.GetAsync("/api/worker/risky?errorRate=0");
        var reset = await httpClient.PostAsync("/api/worker/reset-scenario", content: null);
        var afterReset = await httpClient.GetAsync("/api/worker/risky?errorRate=0");

        Assert.True(first.IsSuccessStatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, reset.StatusCode);
        Assert.True(afterReset.IsSuccessStatusCode);
    }

    [Fact]
    public async Task RiskyEndpoint_UsesConfiguredDegradationInterval()
    {
        using var httpClient = _factory.CreateClient();

        var first = await httpClient.GetAsync("/api/worker/risky?errorRate=0");
        var degradedFirst = await httpClient.GetAsync("/api/worker/risky?errorRate=0");
        var degradedSecond = await httpClient.GetAsync("/api/worker/risky?errorRate=0");
        var recovered = await httpClient.GetAsync("/api/worker/risky?errorRate=0");

        Assert.True(first.IsSuccessStatusCode);
        Assert.False(degradedFirst.IsSuccessStatusCode);
        Assert.False(degradedSecond.IsSuccessStatusCode);
        Assert.True(recovered.IsSuccessStatusCode);
    }

    [Fact]
    public async Task ScenarioEndpoint_ReadsAndUpdatesSettings()
    {
        using var httpClient = _factory.CreateClient();
        var original = await httpClient.GetFromJsonAsync<WorkerScenarioStatus>("/api/worker/scenario");
        Assert.NotNull(original);

        var updated = new WorkerScenarioSettings
        {
            Enabled = true,
            StartRequest = 4,
            EndRequest = 6,
            MinDelay = 2,
            MaxDelay = 4,
            ErrorRate = 0.25
        };

        try
        {
            using var updateResponse = await httpClient.PutAsJsonAsync("/api/worker/scenario", updated);
            Assert.True(updateResponse.IsSuccessStatusCode);

            var status = await updateResponse.Content.ReadFromJsonAsync<WorkerScenarioStatus>();
            Assert.NotNull(status);
            Assert.Equal(updated.StartRequest, status!.Settings.StartRequest);
            Assert.Equal(updated.ErrorRate, status.Settings.ErrorRate);
        }
        finally
        {
            await httpClient.PutAsJsonAsync("/api/worker/scenario", original!.Settings);
        }
    }

    [Fact]
    public async Task ScenarioEndpoint_RejectsInvalidSettings()
    {
        using var httpClient = _factory.CreateClient();
        var invalid = new WorkerScenarioSettings
        {
            Enabled = true,
            StartRequest = 10,
            EndRequest = 5,
            MinDelay = 800,
            MaxDelay = 1000,
            ErrorRate = 0.3
        };

        using var response = await httpClient.PutAsJsonAsync("/api/worker/scenario", invalid);

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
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
