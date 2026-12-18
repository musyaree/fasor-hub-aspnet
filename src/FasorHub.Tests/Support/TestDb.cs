using FasorHub.Data;
using FasorHub.Services;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace FasorHub.Tests.Support;

// The tests run against a real MySQL database that is emptied before every test.
// Set TEST_DB_CONNECTION to use another server; the default is the database of `docker compose up -d db`.
public static class TestDb
{
    public const string Name = "fasor_hub_test";

    private static readonly object Gate = new();
    private static bool ready;

    public static string ConnectionString { get; } = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")
        ?? $"Server=127.0.0.1;Port=3308;Database={Name};User ID=root;Password=fasor;AllowPublicKeyRetrieval=true;CharacterSet=utf8mb4";

    private static readonly string[] Tables = ["booking_time_slot", "bookings", "time_slots", "facilities", "facility_types", "users"];

    public static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseMySql(ConnectionString, Db.ServerVersion).Options);

    // Creates the database and schema once, then empties every table; optionally fills it with the demo data
    public static void Fresh(bool seed)
    {
        EnsureSchema();
        using (var conn = new MySqlConnection(ConnectionString))
        {
            conn.Open();
            Run(conn, "SET FOREIGN_KEY_CHECKS = 0");
            foreach (string table in Tables)
            {
                Run(conn, "TRUNCATE TABLE " + table);
            }
            Run(conn, "SET FOREIGN_KEY_CHECKS = 1");
        }
        if (seed)
        {
            using var db = NewContext();
            Seeder.SeedIfEmptyAsync(db).GetAwaiter().GetResult();
        }
    }

    public static long Count(string sql, params object[] parameters)
    {
        using var conn = new MySqlConnection(ConnectionString);
        conn.Open();
        using var command = Command(conn, sql, parameters);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public static void Exec(string sql, params object[] parameters)
    {
        using var conn = new MySqlConnection(ConnectionString);
        conn.Open();
        using var command = Command(conn, sql, parameters);
        command.ExecuteNonQuery();
    }

    private static void EnsureSchema()
    {
        lock (Gate)
        {
            if (ready)
            {
                return;
            }
            var builder = new MySqlConnectionStringBuilder(ConnectionString);
            string database = builder.Database;
            builder.Database = "";
            using (var conn = new MySqlConnection(builder.ConnectionString))
            {
                conn.Open();
                Run(conn, $"CREATE DATABASE IF NOT EXISTS `{database}` CHARACTER SET utf8mb4");
            }
            using var db = NewContext();
            Db.CreateSchemaAsync(db).GetAwaiter().GetResult();
            ready = true;
        }
    }

    private static void Run(MySqlConnection conn, string sql)
    {
        using var command = new MySqlCommand(sql, conn);
        command.ExecuteNonQuery();
    }

    // {0}, {1}, ... in the sql are filled from the parameters
    private static MySqlCommand Command(MySqlConnection conn, string sql, object[] parameters)
    {
        var command = new MySqlCommand(sql, conn);
        for (int i = 0; i < parameters.Length; i++)
        {
            command.Parameters.AddWithValue("@p" + i, parameters[i]);
            command.CommandText = command.CommandText.Replace("{" + i + "}", "@p" + i);
        }
        return command;
    }
}
