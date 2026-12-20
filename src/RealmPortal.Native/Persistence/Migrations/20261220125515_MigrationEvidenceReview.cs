using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealmPortal.Native.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MigrationEvidenceReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "portal_migration_claims",
                columns: table => new
                {
                    SourceKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    RequestId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Status = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false, collation: "utf8mb4_bin"),
                    PlanDigest = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    AtTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_migration_claims", x => x.SourceKey);
                    table.ForeignKey(
                        name: "FK_portal_migration_claims_portal_migration_requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "portal_migration_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_migration_evidence",
                columns: table => new
                {
                    RequestId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Ciphertext = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    UnlockAttempts = table.Column<int>(type: "int", nullable: false),
                    UnlockWindowTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_migration_evidence", x => x.RequestId);
                    table.ForeignKey(
                        name: "FK_portal_migration_evidence_portal_migration_requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "portal_migration_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateIndex(
                name: "IX_portal_migration_claims_RequestId",
                table: "portal_migration_claims",
                column: "RequestId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "portal_migration_claims");

            migrationBuilder.DropTable(
                name: "portal_migration_evidence");
        }
    }
}
