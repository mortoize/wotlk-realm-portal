using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealmPortal.Native.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPortalData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "portal_audit",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    RealmId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Actor = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    Action = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: false, collation: "utf8mb4_bin"),
                    Reason = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    Result = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    AtTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_audit", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_configuration",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_bin"),
                    RegistrationEnabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    AutomaticRewards = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ClaimExpiry = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    TradeFee = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false, collation: "utf8mb4_bin"),
                    ListingHours = table.Column<int>(type: "int", nullable: false),
                    Theme = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ThemeManifest = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    LegacyImportSha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true, collation: "utf8mb4_bin"),
                    Policies_IncludeDiscoveryRecipes = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_IncludeSecondaryProfessions = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_ProfessionTargetSkill = table.Column<int>(type: "int", nullable: false),
                    Policies_RewardResetHour = table.Column<int>(type: "int", nullable: false),
                    Policies_RewardTimeZone = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    Policies_StoreArmor = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_StoreMounts = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_StorePets = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_StoreWeapons = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_TradeCharacters = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_TradeEpicItems = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_TradeGold = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Policies_UnstuckCooldownMinutes = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_configuration", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_prices",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    Amount = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false, collation: "utf8mb4_bin")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_prices", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_providers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Ordinal = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false, collation: "utf8mb4_bin"),
                    Enabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Status = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_bin"),
                    Environment = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false, collation: "utf8mb4_bin"),
                    ClientId = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false, collation: "utf8mb4_bin")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_providers", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_realms",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Ordinal = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false, collation: "utf8mb4_bin"),
                    Host = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false, collation: "utf8mb4_bin"),
                    Port = table.Column<int>(type: "int", nullable: false),
                    Enabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Username = table.Column<string>(type: "varchar(17)", maxLength: 17, nullable: false, collation: "utf8mb4_bin")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_realms", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_receipts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: false, collation: "utf8mb4_bin"),
                    ActorId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    RequestId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    Hash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    RealmId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    CharacterId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    Action = table.Column<string>(type: "varchar(160)", maxLength: 160, nullable: false, collation: "utf8mb4_bin"),
                    Reason = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    Status = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Message = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    AtTicks = table.Column<long>(type: "bigint", nullable: false),
                    NativeJobId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true, collation: "utf8mb4_bin")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_receipts", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_secrets",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    Ciphertext = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_secrets", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_services",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_bin"),
                    Enabled = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_services", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateIndex(
                name: "IX_portal_audit_RealmId_AtTicks",
                table: "portal_audit",
                columns: new[] { "RealmId", "AtTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_receipts_ActorId_RequestId",
                table: "portal_receipts",
                columns: new[] { "ActorId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_portal_receipts_RealmId_AtTicks",
                table: "portal_receipts",
                columns: new[] { "RealmId", "AtTicks" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "portal_audit");

            migrationBuilder.DropTable(
                name: "portal_configuration");

            migrationBuilder.DropTable(
                name: "portal_prices");

            migrationBuilder.DropTable(
                name: "portal_providers");

            migrationBuilder.DropTable(
                name: "portal_realms");

            migrationBuilder.DropTable(
                name: "portal_receipts");

            migrationBuilder.DropTable(
                name: "portal_secrets");

            migrationBuilder.DropTable(
                name: "portal_services");
        }
    }
}
