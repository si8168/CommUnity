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

        // Set up local file path in device local storage
        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "CommUnityLocal.db3");
        _database = new SQLiteAsyncConnection(dbPath);

        // Automatically create tables if they don't exist
        await _database.CreateTableAsync<User>();
        await _database.CreateTableAsync<Report>();
    }

    // --- Report CRUD Operations ---
    public async Task<List<Report>> GetReportsAsync()
    {
        await Init();
        return await _database.Table<Report>().ToListAsync();
    }

    public async Task<int> SaveReportAsync(Report report)
    {
        await Init();
        if (report.Id != 0)
        {
            return await _database.UpdateAsync(report);
        }
        else
        {
            return await _database.InsertAsync(report);
        }
    }

    public async Task<int> DeleteReportAsync(Report report)
    {
        await Init();
        return await _database.DeleteAsync(report);
    }
}