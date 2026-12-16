using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealmPortal.Native.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurableStoreRulesAndSets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Included",
                table: "portal_store_items",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PriceRule",
                table: "portal_store_items",
                type: "varchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "",
                collation: "utf8mb4_bin");

            migrationBuilder.AddColumn<int>(
                name: "SourceMask",
                table: "portal_store_items",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Subclass",
                table: "portal_store_items",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "portal_store_sets",
                columns: table => new
                {
                    RealmId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Name = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false, collation: "utf8mb4_bin"),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Enabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    DefinitionJson = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_store_sets", x => new { x.RealmId, x.Id });
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateIndex(
                name: "IX_portal_store_items_RealmId_Included_Category_Subclass_ItemId",
                table: "portal_store_items",
                columns: new[] { "RealmId", "Included", "Category", "Subclass", "ItemId" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_store_sets_RealmId_Name_Id",
                table: "portal_store_sets",
                columns: new[] { "RealmId", "Name", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "portal_store_sets");

            migrationBuilder.DropIndex(
                name: "IX_portal_store_items_RealmId_Included_Category_Subclass_ItemId",
                table: "portal_store_items");

            migrationBuilder.DropColumn(
                name: "Included",
                table: "portal_store_items");

            migrationBuilder.DropColumn(
                name: "PriceRule",
                table: "portal_store_items");

            migrationBuilder.DropColumn(
                name: "SourceMask",
                table: "portal_store_items");

            migrationBuilder.DropColumn(
                name: "Subclass",
                table: "portal_store_items");
        }
    }
}
