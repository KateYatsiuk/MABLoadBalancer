using System.Text.Json;
using MABLoadBalancer.Core.Models;

namespace MABLoadBalancer.API.Services;

public sealed class ExperimentReportWriterService
{
    private readonly string _directory;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public ExperimentReportWriterService(IHostEnvironment environment)
    {
        _directory = Path.Combine(environment.ContentRootPath, "data", "experiments");
        Directory.CreateDirectory(_directory);
    }

    public async Task<string> SaveAsync(ExperimentReport report)
    {
        var fileName = $"{report.CompletedAt:yyyyMMdd-HHmmss}-{report.Id:N}.json";
        var path = Path.Combine(_directory, fileName);
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(report, _jsonOptions));
        return path;
    }
}
