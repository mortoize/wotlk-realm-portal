using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealmPortal.Native.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CharacterLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "portal_lifecycle_policies",
                columns: table => new
                {
                    Realm = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Document = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_lifecycle_policies", x => x.Realm);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_migration_requests",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ActorKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    AccountId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Realm = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    RequestId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    SourceRealm = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    SourceName = table.Column<string>(type: "varchar(12)", maxLength: 12, nullable: false, collation: "utf8mb4_bin"),
                    Status = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Snapshot = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    CreatedTicks = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_migration_requests", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_restore_previews",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ActorKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    Realm = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    CharacterGuid = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Document = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    ExpiresTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_restore_previews", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateIndex(
                name: "IX_portal_migration_requests_ActorKey_RequestId",
                table: "portal_migration_requests",
                columns: new[] { "ActorKey", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_portal_migration_requests_Realm_ActorKey_CreatedTicks",
                table: "portal_migration_requests",
                columns: new[] { "Realm", "ActorKey", "CreatedTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_migration_requests_Realm_Status_CreatedTicks",
                table: "portal_migration_requests",
                columns: new[] { "Realm", "Status", "CreatedTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_restore_previews_ExpiresTicks",
                table: "portal_restore_previews",
                column: "ExpiresTicks");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "portal_lifecycle_policies");

            migrationBuilder.DropTable(
                name: "portal_migration_requests");

            migrationBuilder.DropTable(
                name: "portal_restore_previews");
        }
    }
}
