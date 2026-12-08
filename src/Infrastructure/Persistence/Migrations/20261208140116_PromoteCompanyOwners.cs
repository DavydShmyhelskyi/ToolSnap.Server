using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PromoteCompanyOwners : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Дані наявних компаній: той, хто реєструвався раніше, отримував
            // роль admin. У компанії без власника ним стає найстаріший
            // (з активних) адміністратор.
            migrationBuilder.Sql("""
                INSERT INTO roles (id, title)
                SELECT gen_random_uuid(), 'owner'
                WHERE NOT EXISTS (SELECT 1 FROM roles WHERE title = 'owner');

                UPDATE users
                SET role_id = (SELECT id FROM roles WHERE title = 'owner')
                WHERE id IN (
                    SELECT DISTINCT ON (u.company_id) u.id
                    FROM users u
                    JOIN roles r ON r.id = u.role_id
                    WHERE r.title = 'admin'
                      AND NOT EXISTS (
                          SELECT 1
                          FROM users o
                          JOIN roles owner_role ON owner_role.id = o.role_id
                          WHERE o.company_id = u.company_id AND owner_role.title = 'owner')
                    ORDER BY u.company_id, u.is_active DESC, u.created_at, u.id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Хто був власником до міграції, вже не відрізнити — ролі лишаються.
        }
    }
}
