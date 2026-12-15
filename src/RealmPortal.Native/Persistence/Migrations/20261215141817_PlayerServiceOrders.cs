using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealmPortal.Native.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlayerServiceOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "portal_service_orders",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ActorKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    ActorId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ActorName = table.Column<string>(type: "varchar(17)", maxLength: 17, nullable: false, collation: "utf8mb4_bin"),
                    RequestId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_bin"),
                    RequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    QuoteId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    RealmId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Kind = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    CharacterId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    Target = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false, collation: "utf8mb4_bin"),
                    Price = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false, collation: "utf8mb4_bin"),
                    Status = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Message = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false, collation: "utf8mb4_bin"),
                    NativeRequestId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    NativeOperationId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true, collation: "utf8mb4_bin"),
                    ActiveTargetKey = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: true, collation: "utf8mb4_bin"),
                    CreatedTicks = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_service_orders", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_service_quotes",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ActorKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    QuoteJson = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    Context = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    SettingsRevision = table.Column<int>(type: "int", nullable: false),
                    ExpiresTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_service_quotes", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateIndex(
                name: "IX_portal_service_orders_ActiveTargetKey",
                table: "portal_service_orders",
                column: "ActiveTargetKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_portal_service_orders_ActorKey_CreatedTicks",
                table: "portal_service_orders",
                columns: new[] { "ActorKey", "CreatedTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_service_orders_ActorKey_RequestId",
                table: "portal_service_orders",
                columns: new[] { "ActorKey", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_portal_service_orders_QuoteId",
                table: "portal_service_orders",
                column: "QuoteId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_portal_service_quotes_ActorKey_ExpiresTicks",
                table: "portal_service_quotes",
                columns: new[] { "ActorKey", "ExpiresTicks" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "portal_service_orders");

            migrationBuilder.DropTable(
                name: "portal_service_quotes");
        }
    }
}
