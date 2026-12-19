using Microsoft.EntityFrameworkCore;

namespace ParkMitra_BE.Helpers;

public static class DbErrors
{
    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is Npgsql.PostgresException { SqlState: "23505" };
}