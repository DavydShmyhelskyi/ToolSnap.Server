namespace Application.Common.Persistence
{
    public static class UniqueViolation
    {
        // Detects a PostgreSQL unique-constraint violation without coupling the
        // Application layer to EF Core or Npgsql: Npgsql's PostgresException
        // message is prefixed with the SQLSTATE, e.g.
        // "23505: duplicate key value violates unique constraint \"ix_roles_title\"",
        // and EF wraps it in a DbUpdateException, so we walk the inner chain.
        public static bool Is(Exception ex)
        {
            for (var e = ex; e is not null; e = e.InnerException)
            {
                if (e.Message.StartsWith("23505") ||
                    e.Message.Contains("duplicate key value violates unique constraint"))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
