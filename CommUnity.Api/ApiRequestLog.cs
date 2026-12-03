namespace CommUnity.Api;

public sealed class ApiRequestLog
{
    public sealed record Entry(long Id, DateTimeOffset TimestampUtc, string Method, string Route,
        int StatusCode, long DurationMs, string? Summary);

    private const int Capacity = 100;
    private readonly Queue<Entry> _entries = new();
    private readonly object _sync = new();
    private long _nextId;

    public void Add(string method, string route, int statusCode, long durationMs, Exception? exception = null)
    {
        var summary = SafeSummary(statusCode, exception);
        lock (_sync)
        {
            if (_entries.Count == Capacity)
                _entries.Dequeue();
            _entries.Enqueue(new Entry(++_nextId, DateTimeOffset.UtcNow, method, route,
                statusCode, durationMs, summary));
        }
    }

    public Entry[] Snapshot()
    {
        lock (_sync)
            return _entries.Reverse().ToArray();
    }

    private static string? SafeSummary(int statusCode, Exception? exception)
    {
        if (exception is TimeoutException or OperationCanceledException)
            return "The request was cancelled or timed out.";
        if (exception is System.Data.Common.DbException)
            return "A database operation failed.";
        if (exception is UnauthorizedAccessException)
            return "The API could not access a required resource.";
        if (exception is not null || statusCode >= 500)
            return "The API encountered an internal error.";

        return statusCode switch
        {
            400 => "The request was invalid.",
            401 => "Sign-in is required.",
            403 => "Access was denied.",
            404 => "The route or resource was not found.",
            405 => "This method is not allowed for the route.",
            409 => "The request conflicted with the current state.",
            429 => "Too many requests were sent.",
            >= 400 => "The API rejected the request.",
            _ => null
        };
    }
}
