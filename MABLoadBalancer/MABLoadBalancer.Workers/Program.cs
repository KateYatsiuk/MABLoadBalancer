using MABLoadBalancer.Workers.Controllers;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:5000");

builder.Services.AddControllers();
builder.Services.AddSingleton<WorkerRequestState>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new 
{ 
    status = "healthy", 
    timestamp = DateTime.UtcNow,
    workerName = Environment.GetEnvironmentVariable("WorkerName")
}));

app.MapControllers();
Console.WriteLine($"Worker starting: {Environment.GetEnvironmentVariable("WorkerName")}");
Console.WriteLine($"Listening on: {Environment.GetEnvironmentVariable("ASPNETCORE_URLS")}");

app.Run();

public partial class Program;
