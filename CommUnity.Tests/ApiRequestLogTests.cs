using System.Text.Json;
using CommUnity.Api;

namespace CommUnity.Tests;

public sealed class ApiRequestLogTests
{
    [Fact]
    public void ExceptionTextIsNotExposed()
    {
        var log = new ApiRequestLog();
        log.Add("GET", "/api/reports/{id:int}", 500, 12,
            new InvalidOperationException("ConnectionString=private-secret"));

        var entry = Assert.Single(log.Snapshot());
        Assert.Equal("The API encountered an internal error.", entry.Summary);
        Assert.DoesNotContain("private-secret", JsonSerializer.Serialize(entry));
    }

    [Fact]
    public void KeepsOnlyTheLatestHundredEntries()
    {
        var log = new ApiRequestLog();
        for (var i = 0; i < 101; i++)
            log.Add("GET", "/api/version", 200, i);

        var entries = log.Snapshot();
        Assert.Equal(100, entries.Length);
        Assert.Equal(101, entries[0].Id);
        Assert.Equal(2, entries[^1].Id);
    }
}
