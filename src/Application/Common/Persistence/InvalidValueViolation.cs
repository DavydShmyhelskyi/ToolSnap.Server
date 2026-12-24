namespace Application.Common.Persistence
{
    /// <summary>
    /// База не може зберегти саме це значення: задовгий текст (22001), завелике число (22003),
    /// заборонений символ (22021). Повтор того самого запиту нічого не змінить.
    /// </summary>
    public static class InvalidValueViolation
    {
        public const string Message = "Завеликий текст або число: виправте й надішліть ще раз.";

        public static bool Is(Exception ex)
        {
            for (var e = ex; e is not null; e = e.InnerException)
            {
                if (e.Message.StartsWith("22001") || e.Message.StartsWith("22003") || e.Message.StartsWith("22021"))
                    return true;
            }

            return false;
        }
    }
}
