using Npgsql;

namespace CarService.Data;

public static class DbErrors
{
    public static bool IsUniqueViolation(Exception exception) =>
        exception.InnerException is PostgresException { SqlState: "23505" };

    public static bool IsForeignKeyViolation(Exception exception) =>
        exception.InnerException is PostgresException { SqlState: "23503" };
}
