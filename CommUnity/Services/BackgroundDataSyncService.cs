namespace CommUnity.Services;

public enum BackgroundDataKind
{
    CareRequests,
    VolunteerTasks,
    Messages,
    Admin
}

public sealed class BackgroundDataSyncService
{
    private static readonly TimeSpan SyncInterval = TimeSpan.FromMinutes(5);
    private readonly DatabaseService _database;
    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _authenticatedGate = new(1, 1);
    private CancellationTokenSource? _cancellation;
    private DateTimeOffset _lastAuthenticatedSyncAt;
    private int _lastAuthenticatedGeneration = -1;

    public event EventHandler? ReportsUpdated;
    public event Action<BackgroundDataKind>? DataUpdated;

    public BackgroundDataSyncService(DatabaseService database)
    {
        _database = database;
    }

    public void Start()
    {
        lock (_stateLock)
        {
            if (_cancellation is not null)
                return;
            var cancellation = new CancellationTokenSource();
            _cancellation = cancellation;
            _ = Task.Run(() => RunAsync(cancellation));
        }
    }

    public void RequestSync()
    {
        Start();
        CancellationToken token;
        lock (_stateLock)
        {
            if (_cancellation is null)
                return;
            token = _cancellation.Token;
        }
        _ = Task.Run(() => RunRequestedSyncAsync(token));
    }

    public void Stop()
    {
        CancellationTokenSource? cancellation;
        lock (_stateLock)
        {
            cancellation = _cancellation;
            _cancellation = null;
        }
        try { cancellation?.Cancel(); }
        catch (ObjectDisposedException) { /* A completed loop already disposed its token. */ }
    }

    private async Task RunAsync(CancellationTokenSource cancellation)
    {
        try
        {
            // Let the first screen render before starting network prefetch.
            await Task.Delay(TimeSpan.FromSeconds(2), cancellation.Token);
            await SyncCycleAsync(cancellation.Token);
            using var timer = new PeriodicTimer(SyncInterval);
            while (await timer.WaitForNextTickAsync(cancellation.Token))
                await SyncCycleAsync(cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // The app stopped or its window was destroyed.
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Background data sync loop] {ex}");
        }
        finally
        {
            lock (_stateLock)
            {
                if (ReferenceEquals(_cancellation, cancellation))
                    _cancellation = null;
            }
            cancellation.Dispose();
        }
    }

    private async Task RunRequestedSyncAsync(CancellationToken cancellationToken)
    {
        try { await SyncAuthenticatedAsync(cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Requested data sync] {ex}"); }
    }

    private Task SyncCycleAsync(CancellationToken cancellationToken) =>
        Task.WhenAll(TrySyncReportsAsync(cancellationToken),
            SyncAuthenticatedAsync(cancellationToken));

    private async Task SyncAuthenticatedAsync(CancellationToken cancellationToken)
    {
        await _authenticatedGate.WaitAsync(cancellationToken);
        try
        {
            if (!_database.HasAuthenticatedSession)
                return;
            var generation = UserSession.Generation;
            if (generation == _lastAuthenticatedGeneration &&
                DateTimeOffset.UtcNow - _lastAuthenticatedSyncAt < TimeSpan.FromMinutes(1))
                return;

            await TryFetchAsync(() => _database.GetCareRequestsAsync(),
                BackgroundDataKind.CareRequests, cancellationToken);
            await TryFetchAsync(() => _database.GetVolunteerTasksAsync(),
                BackgroundDataKind.VolunteerTasks, cancellationToken);
            await TryFetchAsync(() => _database.GetMessagesAsync(),
                BackgroundDataKind.Messages, cancellationToken);
            if (UserSession.IsAdmin)
            {
                var users = await TryFetchAsync(() => _database.GetAdminUsersAsync(),
                    BackgroundDataKind.Admin, cancellationToken);
                var reports = await TryFetchAsync(() => _database.GetContentReportsAsync(),
                    BackgroundDataKind.Admin, cancellationToken);
                var history = await TryFetchAsync(() => _database.GetModerationHistoryAsync(),
                    BackgroundDataKind.Admin, cancellationToken);
                if (users && reports && history)
                    NotifyDataUpdated(BackgroundDataKind.Admin);
            }

            _lastAuthenticatedSyncAt = DateTimeOffset.UtcNow;
            _lastAuthenticatedGeneration = generation;
        }
        finally
        {
            _authenticatedGate.Release();
        }
    }

    private async Task TrySyncReportsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var previousVersion = _database.ReportsVersion;
            await _database.GetReportsAsync(cancellationToken: cancellationToken);
            if (!_database.ReportsRefreshFailed && _database.ReportsVersion != previousVersion)
                ReportsUpdated?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Background reports sync] {ex}");
        }
    }

    private async Task<bool> TryFetchAsync(Func<Task> fetch, BackgroundDataKind kind,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await fetch();
            cancellationToken.ThrowIfCancellationRequested();
            if (kind != BackgroundDataKind.Admin)
                NotifyDataUpdated(kind);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Background {kind} sync] {ex}");
            return false;
        }
    }

    private void NotifyDataUpdated(BackgroundDataKind kind)
    {
        try { DataUpdated?.Invoke(kind); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Background {kind} view update] {ex}"); }
    }
}
