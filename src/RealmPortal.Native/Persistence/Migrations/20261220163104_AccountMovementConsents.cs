using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealmPortal.Native.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccountMovementConsents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "portal_account_movements",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Domain = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    SourceId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    SourceName = table.Column<string>(type: "varchar(17)", maxLength: 17, nullable: false, collation: "utf8mb4_bin"),
                    TargetId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    TargetName = table.Column<string>(type: "varchar(17)", maxLength: 17, nullable: true, collation: "utf8mb4_bin"),
                    RequestId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_bin"),
                    Kind = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false, collation: "utf8mb4_bin"),
                    Realm = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    CharacterId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    InvitationHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    InvitationCipher = table.Column<string>(type: "text", nullable: false, collation: "utf8mb4_bin"),
                    Status = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    PlanJson = table.Column<string>(type: "longtext", nullable: true, collation: "utf8mb4_bin"),
                    PlanHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    SourceFingerprint = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    TargetFingerprint = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    SourceApproval = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    TargetApproval = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    CreatedTicks = table.Column<long>(type: "bigint", nullable: false),
                    ExpiresTicks = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_account_movements", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateIndex(
                name: "IX_portal_account_movements_Domain_SourceId_CreatedTicks_Id",
                table: "portal_account_movements",
                columns: new[] { "Domain", "SourceId", "CreatedTicks", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_account_movements_Domain_SourceId_RequestId",
                table: "portal_account_movements",
                columns: new[] { "Domain", "SourceId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_portal_account_movements_Domain_TargetId_CreatedTicks_Id",
                table: "portal_account_movements",
                columns: new[] { "Domain", "TargetId", "CreatedTicks", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_account_movements_InvitationHash",
                table: "portal_account_movements",
                column: "InvitationHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "portal_account_movements");
        }
    }
}
