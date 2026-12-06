using Microsoft.EntityFrameworkCore;
using CommUnity.Api.Data; // Ensure this matches your namespace for CommUnityDbContext
using CommUnity.Api.Auth;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Threading.RateLimiting;
using System.Security.Claims;
using CommUnity.Api.Services;
using CommUnity.Api;
using System.Diagnostics;
using Microsoft.AspNetCore.Routing;

var migrateOnly = args.Contains("--migrate", StringComparer.OrdinalIgnoreCase);
var checkMigrationsOnly = args.Contains("--check-migrations", StringComparer.OrdinalIgnoreCase);
var builder = WebApplication.CreateBuilder(
    args.Where(arg => !string.Equals(arg, "--migrate", StringComparison.OrdinalIgnoreCase) &&
                      !string.Equals(arg, "--check-migrations", StringComparison.OrdinalIgnoreCase)).ToArray());

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddSingleton<ApiRequestLog>();
builder.Services.AddScoped<SessionStore>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddAuthentication("Session")
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, SessionAuthenticationHandler>(
        "Session", _ => { });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = 30;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
    options.AddPolicy("email-test", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 3,
            Window = TimeSpan.FromHours(1),
            QueueLimit = 0
        }));
});
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

// Read the database connection string from a private local file on the Pi.
// A URL remains available for local development; a configured source must succeed.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var secretFile = builder.Configuration["DatabaseSecretFile"];
var secretUrl = builder.Configuration["DatabaseSecretUrl"];

if (checkMigrationsOnly)
{
    // Model validation needs a provider, but never opens a database connection.
    connectionString = "Server=localhost;Database=CommUnityDb;Integrated Security=True;TrustServerCertificate=True";
}
else if (!string.IsNullOrWhiteSpace(secretFile))
{
    connectionString = (await File.ReadAllTextAsync(secretFile)).TrimEnd('\r', '\n');
}
else if (!string.IsNullOrWhiteSpace(secretUrl))
{
    if (!Uri.TryCreate(secretUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        throw new InvalidOperationException("DatabaseSecretUrl must be an HTTPS URL.");

    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    connectionString = (await http.GetStringAsync(uri)).TrimEnd('\r', '\n');
}

if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("No database connection string is configured.");

builder.Services.AddDbContext<CommUnityDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddScoped<PushNotificationService>();
builder.Services.AddSingleton<MessageNotificationQueue>();
builder.Services.AddHostedService(services => services.GetRequiredService<MessageNotificationQueue>());

if (!checkMigrationsOnly && !migrateOnly && FirebaseAdmin.FirebaseApp.DefaultInstance == null)
{
    var firebaseCredPath = builder.Configuration["Firebase:ServiceAccountPath"]
        ?? Environment.GetEnvironmentVariable("FIREBASE_CREDENTIALS_PATH")
        ?? "/etc/community/firebase-service-account.json";

    if (File.Exists(firebaseCredPath))
    {
        FirebaseAdmin.FirebaseApp.Create(new FirebaseAdmin.AppOptions
        {
            Credential = Google.Apis.Auth.OAuth2.GoogleCredential.FromFile(firebaseCredPath)
        });
    }
}

var app = builder.Build();

if (checkMigrationsOnly)
{
    using var scope = app.Services.CreateScope();
    var database = scope.ServiceProvider.GetRequiredService<CommUnityDbContext>();
    var migrationTypes = typeof(CommUnityDbContext).Assembly.GetTypes()
        .Where(type => !type.IsAbstract && typeof(Migration).IsAssignableFrom(type))
        .Select(type => new { type.Name, Id = Attribute.GetCustomAttribute(type, typeof(MigrationAttribute)) as MigrationAttribute })
        .ToArray();
    var missingIds = migrationTypes.Where(type => type.Id is null).Select(type => type.Name).ToArray();
    if (missingIds.Length > 0)
        throw new InvalidOperationException("Migrations missing an ID: " + string.Join(", ", missingIds));
    var duplicateIds = migrationTypes.GroupBy(type => type.Id!.Id, StringComparer.Ordinal)
        .Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
    if (duplicateIds.Length > 0)
        throw new InvalidOperationException("Duplicate migration IDs: " + string.Join(", ", duplicateIds));
    if (database.Database.HasPendingModelChanges())
        throw new InvalidOperationException("The current model differs from the migration snapshot. Add or repair a migration before packaging.");
    Console.WriteLine($"Migration check passed: {migrationTypes.Length} unique migrations; model matches snapshot.");
    return;
}

if (migrateOnly)
{
    using var scope = app.Services.CreateScope();
    var database = scope.ServiceProvider.GetRequiredService<CommUnityDbContext>();
    var connection = database.Database.GetDbConnection();
    await connection.OpenAsync();

    if (!string.Equals(connection.Database, "CommUnityDb", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException(
            $"Migration stopped: connected to '{connection.Database}', expected 'CommUnityDb'.");

    static async Task<List<string>> GetProjectTablesAsync(System.Data.Common.DbConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.name
            FROM sys.tables AS t
            INNER JOIN sys.schemas AS s ON s.schema_id = t.schema_id
            WHERE s.name = N'dbo'
              AND t.name IN (N'CareRequests', N'Messages', N'Reports', N'Users', N'VolunteerTasks')
            ORDER BY t.name
            """;
        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            tables.Add(reader.GetString(0));
        return tables;
    }

    var existingTables = await GetProjectTablesAsync(connection);
    var appliedMigrations = (await database.Database.GetAppliedMigrationsAsync()).ToArray();
    if (existingTables.Count > 0 && appliedMigrations.Length == 0)
        throw new InvalidOperationException(
            "Migration stopped: project tables already exist without EF migration history (" +
            string.Join(", ", existingTables) + "). Ask the database owner to review the schema.");

    Console.WriteLine($"Applying CommUnity migrations to {connection.Database}...");
    await database.Database.MigrateAsync();

    if (connection.State != System.Data.ConnectionState.Open)
        await connection.OpenAsync();

    var expectedTables = new[] { "CareRequests", "Messages", "Reports", "Users", "VolunteerTasks" };
    var actualTables = await GetProjectTablesAsync(connection);
    var missingTables = expectedTables.Except(actualTables, StringComparer.OrdinalIgnoreCase).ToArray();
    if (missingTables.Length > 0)
        throw new InvalidOperationException(
            "Migrations finished, but these tables are still missing: " + string.Join(", ", missingTables));

    Console.WriteLine("Migration complete. All five project tables are present.");
    return;
}

app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

var requestLog = app.Services.GetRequiredService<ApiRequestLog>();
app.Use(async (context, next) =>
{
    if (!context.Request.Path.StartsWithSegments("/api"))
    {
        await next(context);
        return;
    }

    var timer = Stopwatch.StartNew();
    var statusCode = StatusCodes.Status500InternalServerError;
    Exception? failure = null;
    try
    {
        await next(context);
        statusCode = context.Response.StatusCode;
    }
    catch (Exception ex)
    {
        failure = ex;
        throw;
    }
    finally
    {
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        if (!string.Equals(route?.Trim('/'), "api/health", StringComparison.OrdinalIgnoreCase))
            requestLog.Add(context.Request.Method, route is null ? "/api/*" : "/" + route.TrimStart('/'),
                statusCode, timer.ElapsedMilliseconds, failure);
    }
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Map API controllers and static assets
app.MapGet("/api/health", () => Results.NoContent());
app.MapGet("/api/version", async (CommUnityDbContext database, CancellationToken cancellationToken) =>
{
    var applied = (await database.Database.GetAppliedMigrationsAsync(cancellationToken))
        .OrderBy(id => id, StringComparer.Ordinal).ToArray();
    var latestId = applied.LastOrDefault();
    return Results.Ok(new
    {
        Version = applied.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
        DatabaseVersion = applied.Length,
        LatestMigrationId = latestId,
        ApiVersion = typeof(CommUnityDbContext).Assembly.GetName().Version?.ToString(3) ?? "Unknown"
    });
});

app.MapControllers();
app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
