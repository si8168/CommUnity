using SQLite;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;

public class DatabaseService
{
    private SQLiteAsyncConnection _database;

    private async Task Init()
    {
        if (_database != null)
            return;

        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "CommUnityLocal.db3");
        _database = new SQLiteAsyncConnection(dbPath);

        // Create all database tables
        await _database.CreateTableAsync<User>();
        await _database.CreateTableAsync<Report>();
        await _database.CreateTableAsync<CareRequest>();
        await _database.CreateTableAsync<VolunteerTask>();
        await _database.CreateTableAsync<Message>();
    }

    // --- User Operations ---
    public async Task<List<User>> GetUsersAsync() => await InitAndReturn(async () => await _database.Table<User>().ToListAsync());
    public async Task<User> GetUserByEmailAsync(string email) => await InitAndReturn(async () => await _database.Table<User>().Where(u => u.Email == email).FirstOrDefaultAsync());
    public async Task<int> SaveUserAsync(User user) => await InitAndReturn(async () => user.Id != 0 ? await _database.UpdateAsync(user) : await _database.InsertAsync(user));

    // --- Report Operations ---
    public async Task<List<Report>> GetReportsAsync() => await InitAndReturn(async () => await _database.Table<Report>().ToListAsync());
    public async Task<int> SaveReportAsync(Report report) => await InitAndReturn(async () => report.Id != 0 ? await _database.UpdateAsync(report) : await _database.InsertAsync(report));
    public async Task<int> DeleteReportAsync(Report report) => await InitAndReturn(async () => await _database.DeleteAsync(report));

    // --- Care Request Operations ---
    public async Task<List<CareRequest>> GetCareRequestsAsync() => await InitAndReturn(async () => await _database.Table<CareRequest>().ToListAsync());
    public async Task<int> SaveCareRequestAsync(CareRequest request) => await InitAndReturn(async () => request.Id != 0 ? await _database.UpdateAsync(request) : await _database.InsertAsync(request));
    public async Task<int> DeleteCareRequestAsync(CareRequest request) => await InitAndReturn(async () => await _database.DeleteAsync(request));

    // --- Volunteer Task Operations ---
    public async Task<List<VolunteerTask>> GetVolunteerTasksAsync() => await InitAndReturn(async () => await _database.Table<VolunteerTask>().ToListAsync());
    public async Task<int> SaveVolunteerTaskAsync(VolunteerTask task) => await InitAndReturn(async () => task.Id != 0 ? await _database.UpdateAsync(task) : await _database.InsertAsync(task));
    public async Task<VolunteerTask?> GetVolunteerTaskAsync(int id) => await InitAndReturn(async () => await _database.Table<VolunteerTask>().Where(t => t.Id == id).FirstOrDefaultAsync());
    public async Task<bool> TryClaimVolunteerTaskAsync(int id, string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        await Init();
        // Atomic conditional update prevents double claiming even when two views race.
        var changed = await _database.ExecuteAsync("UPDATE VolunteerTask SET Status = ?, AssignedVolunteerEmail = ? WHERE Id = ? AND Status = ? AND (AssignedVolunteerEmail IS NULL OR AssignedVolunteerEmail = '')", "In Progress", email, id, "Pending");
        return changed == 1;
    }

    // --- Message Operations ---
    public async Task<List<Message>> GetMessagesAsync() => await InitAndReturn(async () => await _database.Table<Message>().ToListAsync());
    public async Task<int> SaveMessageAsync(Message message) => await InitAndReturn(async () => await _database.InsertAsync(message));

    // Helper to ensure database is initialized for every call
    private async Task<T> InitAndReturn<T>(Func<Task<T>> action)
    {
        await Init();
        return await action();
    }
}