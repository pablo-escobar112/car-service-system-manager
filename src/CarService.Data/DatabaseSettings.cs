using Npgsql;

namespace CarService.Data;

public sealed class DatabaseSettings
{
    public const string PasswordVariable = "CARSERVICE_DB_PASSWORD";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5432;
    public string Database { get; set; } = "carservice";
    public string Username { get; set; } = "postgres";
    public bool SeedDemoData { get; set; }

    public string BuildConnectionString()
    {
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = Host,
            Port = Port,
            Database = Database,
            Username = Username,
            Password = Environment.GetEnvironmentVariable(PasswordVariable) ?? string.Empty
        };
        return builder.ConnectionString;
    }
}
