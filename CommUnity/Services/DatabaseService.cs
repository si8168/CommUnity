using SQLite;

public class DatabaseService
{
    private SQLiteAsyncConnection _database = null!;
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private bool _initialized;

    private async Task Init()
    {
        if (_initialized) return;

        await _initGate.WaitAsync();
        try
        {
            if (_initialized) return;
            var path = Path.Combine(FileSystem.AppDataDirectory, "CommUnityLocal.db3");
            _database = new SQLiteAsyncConnection(path);

            // CreateTableAsync adds missing columns to existing tables (e.g., CareRequest coordinates).
            await _database.CreateTableAsync<User>();
            await _database.CreateTableAsync<Report>();
            await _database.CreateTableAsync<CareRequest>();
            await _database.CreateTableAsync<VolunteerTask>();
            await _database.CreateTableAsync<Message>();
            await _database.CreateTableAsync<ReportVote>();
            await _database.CreateTableAsync<ReportStatusChange>();
            _initialized = true;
        }
        finally
        {
            _initGate.Release();
        }
    }

    private async Task<T> WithDatabase<T>(Func<Task<T>> action)
    {
        await Init();
        return await action();
    }

    // Users
    public Task<List<User>> GetUsersAsync() =>
        WithDatabase(() => _database.Table<User>().ToListAsync());

    public Task<User?> GetUserByEmailAsync(string email) =>
        WithDatabase(async () => (User?)await _database.Table<User>().Where(u => u.Email == email).FirstOrDefaultAsync());

    public Task<int> SaveUserAsync(User user) =>
        WithDatabase(() => user.Id == 0 ? _database.InsertAsync(user) : _database.UpdateAsync(user));

    public Task<bool> IsAdminAsync(string email) =>
        WithDatabase(async () => await _database.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM User WHERE lower(Email) = ? AND lower(Role) = 'admin'",
            NormaliseEmail(email)) > 0);

    // Reports
    public Task<List<Report>> GetReportsAsync() =>
        WithDatabase(() => _database.Table<Report>().ToListAsync());

    public Task<Report?> GetReportAsync(int id) =>
        WithDatabase(async () => (Report?)await _database.Table<Report>().Where(r => r.Id == id).FirstOrDefaultAsync());

    public Task<int> SaveReportAsync(Report report) =>
        WithDatabase(() => report.Id == 0 ? _database.InsertAsync(report) : _database.UpdateAsync(report));

    public async Task<int> DeleteReportAsync(Report report)
    {
        await Init();
        int changed = 0;
        await _database.RunInTransactionAsync(db =>
        {
            db.Execute("DELETE FROM ReportVote WHERE ReportId = ?", report.Id);
            db.Execute("DELETE FROM ReportStatusChange WHERE ReportId = ?", report.Id);
            changed = db.Delete(report);
        });
        return changed;
    }

    private static string NormaliseEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    public async Task<bool> HasVotedForReportAsync(int reportId, string email)
    {
        var voter = NormaliseEmail(email);
        if (reportId <= 0 || voter.Length == 0) return false;
        return await WithDatabase(async () => await _database.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM ReportVote WHERE ReportId = ? AND VoterEmail = ?",
            reportId, voter) > 0);
    }

    public async Task<bool> TryAddReportVoteAsync(int reportId, string email)
    {
        var voter = NormaliseEmail(email);
        if (reportId <= 0 || voter.Length == 0) return false;
        await Init();
        var added = false;
        await _database.RunInTransactionAsync(db =>
        {
            if (db.ExecuteScalar<int>("SELECT COUNT(*) FROM Report WHERE Id = ?", reportId) == 0)
                return;

            // INSERT OR IGNORE plus the unique index is safe against double-click/retries.
            var inserted = db.Execute(
                "INSERT OR IGNORE INTO ReportVote (ReportId, VoterEmail, DateVotedUtcTicks) VALUES (?, ?, ?)",
                reportId, voter, DateTime.UtcNow.Ticks);
            if (inserted == 1)
            {
                db.Execute("UPDATE Report SET Votes = Votes + 1 WHERE Id = ?", reportId);
                added = true;
            }
        });
        return added;
    }

    public async Task<bool> TryRemoveReportVoteAsync(int reportId, string email)
    {
        var voter = NormaliseEmail(email);
        if (reportId <= 0 || voter.Length == 0) return false;
        await Init();
        var removed = false;
        await _database.RunInTransactionAsync(db =>
        {
            if (db.Execute("DELETE FROM ReportVote WHERE ReportId = ? AND VoterEmail = ?", reportId, voter) == 1)
            {
                db.Execute("UPDATE Report SET Votes = MAX(0, Votes - 1) WHERE Id = ?", reportId);
                removed = true;
            }
        });
        return removed;
    }

    public Task<List<ReportStatusChange>> GetReportStatusHistoryAsync(int reportId) =>
        WithDatabase(() => _database.Table<ReportStatusChange>()
            .Where(s => s.ReportId == reportId)
            .OrderByDescending(s => s.ChangedAtUtcTicks).ToListAsync());

    public async Task<bool> TryUpdateReportStatusAsync(int reportId, string status, string actorEmail)
    {
        var actor = NormaliseEmail(actorEmail);
        if (reportId <= 0 || actor.Length == 0 ||
            status is not ("Active" or "In Progress" or "Resolved"))
            return false;
        await Init();
        var updated = false;
        await _database.RunInTransactionAsync(db =>
        {
            // Authority check happens inside the transaction, not just in the UI.
            if (db.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM User WHERE lower(Email) = ? AND lower(Role) = 'admin'", actor) == 0)
                return;

            var report = db.Find<Report>(reportId);
            if (report is null || report.Status == status) return;
            var oldStatus = report.Status;
            if (db.Execute("UPDATE Report SET Status = ? WHERE Id = ? AND Status = ?",
                    status, reportId, oldStatus) != 1)
                return;
            db.Insert(new ReportStatusChange
            {
                ReportId = reportId,
                PreviousStatus = oldStatus,
                NewStatus = status,
                ChangedByEmail = actor,
                ChangedAtUtcTicks = DateTime.UtcNow.Ticks
            });
            updated = true;
        });
        return updated;
    }

    // Care requests
    public Task<List<CareRequest>> GetCareRequestsAsync() =>
        WithDatabase(() => _database.Table<CareRequest>().ToListAsync());

    public Task<int> SaveCareRequestAsync(CareRequest request) =>
        WithDatabase(() => request.Id == 0 ? _database.InsertAsync(request) : _database.UpdateAsync(request));

    public Task<int> DeleteCareRequestAsync(CareRequest request) =>
        WithDatabase(() => _database.DeleteAsync(request));

    // Volunteer tasks
    public Task<List<VolunteerTask>> GetVolunteerTasksAsync() =>
        WithDatabase(() => _database.Table<VolunteerTask>().ToListAsync());

    public Task<VolunteerTask?> GetVolunteerTaskAsync(int id) =>
        WithDatabase(async () => (VolunteerTask?)await _database.Table<VolunteerTask>().Where(t => t.Id == id).FirstOrDefaultAsync());

    public Task<int> SaveVolunteerTaskAsync(VolunteerTask task) =>
        WithDatabase(() => task.Id == 0 ? _database.InsertAsync(task) : _database.UpdateAsync(task));

    public async Task<bool> TryClaimVolunteerTaskAsync(int id, string email)
    {
        var volunteer = NormaliseEmail(email);
        if (id <= 0 || volunteer.Length == 0) return false;
        return await WithDatabase(async () => await _database.ExecuteAsync(
            "UPDATE VolunteerTask SET Status = ?, AssignedVolunteerEmail = ? " +
            "WHERE Id = ? AND Status = ? AND (AssignedVolunteerEmail IS NULL OR AssignedVolunteerEmail = '')",
            "In Progress", volunteer, id, "Pending") == 1);
    }

    public async Task<bool> TryCompleteVolunteerTaskAsync(int id, string email)
    {
        var volunteer = NormaliseEmail(email);
        if (id <= 0 || volunteer.Length == 0) return false;
        return await WithDatabase(async () => await _database.ExecuteAsync(
            "UPDATE VolunteerTask SET Status = ? WHERE Id = ? AND Status = ? " +
            "AND lower(AssignedVolunteerEmail) = ?",
            "Completed", id, "In Progress", volunteer) == 1);
    }

    // Messages
    public Task<List<Message>> GetMessagesAsync() =>
        WithDatabase(() => _database.Table<Message>().ToListAsync());

    public Task<int> SaveMessageAsync(Message message) =>
        WithDatabase(() => _database.InsertAsync(message));
}
