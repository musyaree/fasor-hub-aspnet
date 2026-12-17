using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace FasorHub.Data;

// Connection settings, schema creation, and transaction helpers shared by every service
public static partial class Db
{
    // A full connection string wins, otherwise it is built from DB_* values, then Railway's MYSQL* values
    public static string ConnectionString(IConfiguration config)
    {
        string? full = config.GetConnectionString("Default");
        if (!string.IsNullOrWhiteSpace(full))
        {
            return full;
        }
        var builder = new MySqlConnectionStringBuilder
        {
            Server = Env("DB_HOST", "MYSQLHOST", "127.0.0.1"),
            Port = uint.Parse(Env("DB_PORT", "MYSQLPORT", "3308")),
            Database = Env("DB_NAME", "MYSQLDATABASE", "fasor_hub"),
            UserID = Env("DB_USER", "MYSQLUSER", "fasor"),
            Password = Env("DB_PASSWORD", "MYSQLPASSWORD", "fasor"),
            MaximumPoolSize = uint.Parse(Env("DB_POOL", "DB_POOL", "8")),
            CharacterSet = "utf8mb4",
            AllowPublicKeyRetrieval = true,
            SslMode = MySqlSslMode.Preferred,
        };
        return builder.ConnectionString;
    }

    public static readonly MySqlServerVersion ServerVersion = new(new Version(8, 0, 36));

    private static string Env(string key, string fallbackKey, string fallback)
    {
        string? value = Environment.GetEnvironmentVariable(key);
        if (string.IsNullOrWhiteSpace(value))
        {
            value = Environment.GetEnvironmentVariable(fallbackKey);
        }
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    // Runs every statement of Resources/schema.sql; each one is CREATE TABLE IF NOT EXISTS, so running it again is harmless
    public static async Task CreateSchemaAsync(AppDbContext db)
    {
        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("schema.sql")
            ?? throw new InvalidOperationException("The schema file is missing");
        using var reader = new StreamReader(stream);
        string sql = CommentLine().Replace(await reader.ReadToEndAsync(), "");
        foreach (string statement in StatementEnd().Split(sql))
        {
            if (!string.IsNullOrWhiteSpace(statement))
            {
                await db.Database.ExecuteSqlRawAsync(statement);
            }
        }
    }

    // Runs the work in one transaction: committed when it returns, rolled back when it throws
    public static async Task<T> InTransactionAsync<T>(this AppDbContext db, Func<Task<T>> work)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        T result = await work();
        await tx.CommitAsync();
        return result;
    }

    public static Task InTransactionAsync(this AppDbContext db, Func<Task> work) =>
        db.InTransactionAsync(async () =>
        {
            await work();
            return true;
        });

    // True when a save failed because a unique index already holds the value
    public static bool IsDuplicateKey(Exception e) =>
        (e as MySqlException ?? e.InnerException as MySqlException)?.ErrorCode == MySqlErrorCode.DuplicateKeyEntry;

    [GeneratedRegex(@"(?m)^--.*$")]
    private static partial Regex CommentLine();

    [GeneratedRegex(@";\s*\n")]
    private static partial Regex StatementEnd();
}
