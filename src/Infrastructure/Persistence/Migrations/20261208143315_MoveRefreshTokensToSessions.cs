using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MoveRefreshTokensToSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Чинні входи зберігаються: токен лишається тим самим, у базі тепер
            // тільки його SHA-256 (той самий, що рахує застосунок).
            migrationBuilder.Sql(
                """
                insert into user_sessions (id, user_id, client, token_hash, created_at, last_used_at, expires_at)
                select gen_random_uuid(), u.id, 'mobile',
                       encode(sha256(convert_to(u.refresh_token, 'UTF8')), 'hex'),
                       timezone('utc', now()), timezone('utc', now()), u.refresh_token_expiry_time
                from users u
                where u.refresh_token is not null
                  and u.refresh_token_expiry_time > now();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
