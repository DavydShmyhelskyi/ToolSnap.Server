using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkDamageReportsToLiabilities : Migration
    {
        /// <summary>
        /// Репорт без рішення отримує посилання на повідомлення про пошкодження тієї самої видачі й людини (статус 7), якщо воно
        /// ще чекає. Без посилання пошкодження, підтверджене в «Боргах», стало б другим боргом. Інших даних не змінює.
        /// </summary>
        public const string LinkSql = """
            UPDATE damage_reports r SET liability_id = l.id
            FROM tool_liabilities l
            WHERE r.liability_id IS NULL AND r.decided_at IS NULL AND r.tool_id IS NOT NULL
              AND l.tool_assignment_id = r.assignment_id AND l.user_id = r.responsible_user_id
              AND l.closed_at IS NULL AND l.status = 7
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(LinkSql);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Посилання лишається: старіша версія його не читає.
        }
    }
}
