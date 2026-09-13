namespace Application.Common.Persistence
{
    public static class ForeignKeyViolation
    {
        // Те саме, що UniqueViolation, але для порушення зовнішнього ключа:
        // SQLSTATE 23503 ("update or delete on table ... violates foreign key
        // constraint"). Дозволяє відповісти 409 замість 500, коли довідник
        // намагаються видалити, поки на нього посилаються записи.
        public static bool Is(Exception ex)
        {
            for (var e = ex; e is not null; e = e.InnerException)
            {
                if (e.Message.StartsWith("23503") ||
                    e.Message.Contains("violates foreign key constraint"))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
