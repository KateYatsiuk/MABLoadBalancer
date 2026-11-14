using MABLoadBalancer.Core.Algorithms;
using MABLoadBalancer.Core.Models;
using MABLoadBalancer.Core.Services;
using MABLoadBalancer.Core.Strategies;
using MABLoadBalancer.API.Services;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? [];

    options.AddPolicy("Dashboard", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// HttpClient for proxying requests
builder.Services.AddHttpClient();
builder.Services.AddSingleton<ExperimentReportWriterService>();

builder.Services.AddSingleton<LoadBalancerService>(sp =>
{
    var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
    var httpClient = httpClientFactory.CreateClient();
    httpClient.Timeout = TimeSpan.FromSeconds(30);

    var service = new LoadBalancerService(httpClient);
    var isDocker = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";

    // Add workers (to appsettings.json)
    service.AddWorker(new WorkerNode
    {
        Id = "worker-1",
        Name = "Fast Worker",
        Endpoint = isDocker ? "http://worker-fast:5000" : "http://localhost:5001"
    });

    service.AddWorker(new WorkerNode
    {
        Id = "worker-2",
        Name = "Medium Worker",
        Endpoint = isDocker ? "http://worker-medium:5000" : "http://localhost:5002"
    });

    service.AddWorker(new WorkerNode
    {
        Id = "worker-3",
        Name = "Slow Worker",
        Endpoint = isDocker ? "http://worker-slow:5000" : "http://localhost:5003"
    });

    service.AddStrategy("round-robin", new RoundRobinStrategy());
    service.AddStrategy("epsilon-greedy-01", new MabStrategy(new EpsilonGreedyMab(0.1)));
    service.AddStrategy("epsilon-greedy-02", new MabStrategy(new EpsilonGreedyMab(0.2)));
    service.AddStrategy("ucb", new MabStrategy(new UcbAlgorithm(1.41)));
    service.AddStrategy("thompson", new MabStrategy(new ThompsonSamplingMab()));

    return service;
});

builder.Services.AddSignalR();

var app = builder.Build();

// Configure the HTTP request pipeline.
//if (app.Environment.IsDevelopment())
//{
app.UseSwagger();
app.UseSwaggerUI();
//}

// app.UseHttpsRedirection();

app.UseCors("Dashboard");
app.UseAuthorization();
app.MapControllers();

// Background health check
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));

var loadBalancer = app.Services.GetRequiredService<LoadBalancerService>();
var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

Timer? healthCheckTimer = null;
lifetime.ApplicationStarted.Register(() =>
{
    healthCheckTimer = new Timer(async _ =>
    {
        await loadBalancer.PerformHealthCheckAsync();
    }, null, TimeSpan.Zero, TimeSpan.FromSeconds(30));
});
lifetime.ApplicationStopping.Register(() => healthCheckTimer?.Dispose());

app.Run();
