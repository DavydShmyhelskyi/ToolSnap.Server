using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserDevices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_devices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fcm_token = table.Column<string>(type: "text", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    fcm_lookup = table.Column<string>(type: "varchar(64)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_devices", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_devices_user_sessions_session_id",
                        column: x => x.session_id,
                        principalTable: "user_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_devices_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_user_devices_fcm_lookup",
                table: "user_devices",
                column: "fcm_lookup",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_devices_session_id",
                table: "user_devices",
                column: "session_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_devices_user_id",
                table: "user_devices",
                column: "user_id");
            // Наявні токени переносимо: кожному користувачу з чинною мобільною сесією
            // дістається один пристрій, прив'язаний до його найсвіжішої сесії.
            // Хеш ідентифікатора (fcm_lookup) заповнить застосунок при запуску.
            migrationBuilder.Sql(@"
                INSERT INTO user_devices (id, user_id, session_id, fcm_token, updated_at)
                SELECT gen_random_uuid(), u.id, s.id, u.fcm_token, now()
                FROM users u
                CROSS JOIN LATERAL (
                    SELECT us.id FROM user_sessions us
                    WHERE us.user_id = u.id AND us.client = 'mobile'
                      AND us.revoked_at IS NULL AND us.expires_at > now()
                    ORDER BY us.last_used_at DESC LIMIT 1) s
                WHERE u.fcm_token IS NOT NULL AND u.fcm_token <> '';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_devices");
        }
    }
}
