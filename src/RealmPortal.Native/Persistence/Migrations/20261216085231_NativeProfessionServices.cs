using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealmPortal.Native.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NativeProfessionServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanCancel",
                table: "portal_service_orders",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReconcileLease",
                table: "portal_service_orders",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true,
                collation: "utf8mb4_bin");

            migrationBuilder.AddColumn<long>(
                name: "ReconcileUntilTicks",
                table: "portal_service_orders",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "ContextJson",
                table: "portal_receipts",
                type: "longtext",
                nullable: true,
                collation: "utf8mb4_bin");

            migrationBuilder.AddColumn<string>(
                name: "ProfessionJson",
                table: "portal_configuration",
                type: "longtext",
                nullable: true,
                collation: "utf8mb4_bin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CanCancel",
                table: "portal_service_orders");

            migrationBuilder.DropColumn(
                name: "ReconcileLease",
                table: "portal_service_orders");

            migrationBuilder.DropColumn(
                name: "ReconcileUntilTicks",
                table: "portal_service_orders");

            migrationBuilder.DropColumn(
                name: "ContextJson",
                table: "portal_receipts");

            migrationBuilder.DropColumn(
                name: "ProfessionJson",
                table: "portal_configuration");
        }
    }
}
