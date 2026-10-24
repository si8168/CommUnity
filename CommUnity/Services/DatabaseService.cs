using SQLite;
using CommUnity.Models;

namespace CommUnity;

public class DatabaseService
{
    private SQLiteAsyncConnection _database;

    private async Task Init()
    {
        if (_database != null)
            return;

        var databasePath = Path.Combine(FileSystem.AppDataDirectory, "community.db3");
        _database = new SQLiteAsyncConnection(databasePath);

        // Initialize all tables
        await _database.CreateTableAsync<User>();
        await _database.CreateTableAsync<Report>();
        await _database.CreateTableAsync<CareRequest>();
        await _database.CreateTableAsync<VolunteerTask>();
        await _database.CreateTableAsync<Message>();
    }

    // --- Users ---
    public async Task<List<User>> GetUsersAsync()
    {
        await Init();
        return await _database.Table<User>().ToListAsync();
    }

    public async Task<User> GetUserByEmailAsync(string email)
    {
        await Init();
        return await _database.Table<User>().Where(u => u.Email == email).FirstOrDefaultAsync();
    }

    public async Task<int> SaveUserAsync(User user)
    {
        await Init();
        return await _database.InsertAsync(user);
    }

    // --- Care Requests ---
    public async Task<List<CareRequest>> GetCareRequestsAsync()
    {
        await Init();
        return await _database.Table<CareRequest>().ToListAsync();
    }

    public async Task<int> SaveCareRequestAsync(CareRequest careRequest)
    {
        await Init();
        return careRequest.Id != 0 ? await _database.UpdateAsync(careRequest) : await _database.InsertAsync(careRequest);
    }

    // --- Volunteer Tasks ---
    public async Task<List<VolunteerTask>> GetVolunteerTasksAsync()
    {
        await Init();
        return await _database.Table<VolunteerTask>().ToListAsync();
    }

    public async Task<int> SaveVolunteerTaskAsync(VolunteerTask task)
    {
        await Init();
        return await _database.InsertAsync(task);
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