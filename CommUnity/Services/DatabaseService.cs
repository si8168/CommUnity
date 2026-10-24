using SQLite;
using CommUnity.Models;

public class DatabaseService
{
    private SQLiteAsyncConnection _database;

    private async Task Init()
    {
        if (_database != null)
            return;

        var databasePath = Path.Combine(FileSystem.AppDataDirectory, "community.db3");
        _database = new SQLiteAsyncConnection(databasePath);

        // Initialize tables
        await _database.CreateTableAsync<User>();
        await _database.CreateTableAsync<Report>();
        await _database.CreateTableAsync<CareRequest>();
        await _database.CreateTableAsync<VolunteerTask>();
        await _database.CreateTableAsync<Message>();
    }

    // --- Care Requests (Your specific page feature) ---
    public async Task<List<CareRequest>> GetCareRequestsAsync()
    {
        await Init();
        return await _database.Table<CareRequest>().ToListAsync();
    }

    public async Task<int> SaveCareRequestAsync(CareRequest careRequest)
    {
        await Init();
        if (careRequest.Id != 0)
            return await _database.UpdateAsync(careRequest);
        else
            return await _database.InsertAsync(careRequest);
    }

    // --- Reports ---
    public async Task<List<Report>> GetReportsAsync()
    {
        await Init();
        return await _database.Table<Report>().ToListAsync();
    }

    public async Task<int> SaveReportAsync(Report report)
    {
        await Init();
        return await _database.InsertAsync(report);
    }

    // --- Messages ---
    public async Task<List<Message>> GetMessagesAsync()
    {
        await Init();
        return await _database.Table<Message>().ToListAsync();
    }

    public async Task<int> SaveMessageAsync(Message message)
    {
        await Init();
        return await _database.InsertAsync(message);
    }
}