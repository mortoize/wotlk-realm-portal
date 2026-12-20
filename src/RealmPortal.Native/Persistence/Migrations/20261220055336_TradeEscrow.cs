using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealmPortal.Native.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TradeEscrow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "portal_trade_listings",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    RealmId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Kind = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false, collation: "utf8mb4_bin"),
                    Name = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false, collation: "utf8mb4_bin"),
                    SellerKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    SellerId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    SellerName = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false, collation: "utf8mb4_bin"),
                    SourceCharacter = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    BuyerKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true, collation: "utf8mb4_bin"),
                    BuyerId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    ReceiverCharacter = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    OrderId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    Quantity = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false, collation: "utf8mb4_bin"),
                    Price = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false, collation: "utf8mb4_bin"),
                    PriceSort = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false, collation: "utf8mb4_bin"),
                    Fee = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false, collation: "utf8mb4_bin"),
                    ItemId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    Status = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Message = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false, collation: "utf8mb4_bin"),
                    ActiveAssetKey = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true, collation: "utf8mb4_bin"),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    CreatedTicks = table.Column<long>(type: "bigint", nullable: false),
                    ExpiresTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_trade_listings", x => x.Id);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_trade_policies",
                columns: table => new
                {
                    RealmId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    Items = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Gold = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Characters = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_trade_policies", x => x.RealmId);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_trade_escrows",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    SnapshotJson = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    NativePayload = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    CustodyProof = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true, collation: "utf8mb4_bin"),
                    DispositionProof = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true, collation: "utf8mb4_bin")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_trade_escrows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_portal_trade_escrows_portal_trade_listings_Id",
                        column: x => x.Id,
                        principalTable: "portal_trade_listings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateTable(
                name: "portal_trade_operations",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ListingId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ActorKey = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_bin"),
                    ActorId = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, collation: "utf8mb4_bin"),
                    ActorName = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false, collation: "utf8mb4_bin"),
                    RequestId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_bin"),
                    RequestJson = table.Column<string>(type: "longtext", nullable: false, collation: "utf8mb4_bin"),
                    Action = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false, collation: "utf8mb4_bin"),
                    Status = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false, collation: "utf8mb4_bin"),
                    Proof = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true, collation: "utf8mb4_bin"),
                    Lease = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true, collation: "utf8mb4_bin"),
                    LeaseUntilTicks = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_trade_operations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_portal_trade_operations_portal_trade_listings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "portal_trade_listings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("Relational:Collation", "utf8mb4_bin");

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_listings_ActiveAssetKey",
                table: "portal_trade_listings",
                column: "ActiveAssetKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_listings_BuyerKey_RealmId_CreatedTicks",
                table: "portal_trade_listings",
                columns: new[] { "BuyerKey", "RealmId", "CreatedTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_listings_RealmId_Status_Kind_CreatedTicks_Id",
                table: "portal_trade_listings",
                columns: new[] { "RealmId", "Status", "Kind", "CreatedTicks", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_listings_RealmId_Status_PriceSort_Id",
                table: "portal_trade_listings",
                columns: new[] { "RealmId", "Status", "PriceSort", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_listings_SellerKey_RealmId_CreatedTicks",
                table: "portal_trade_listings",
                columns: new[] { "SellerKey", "RealmId", "CreatedTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_listings_Status_ExpiresTicks",
                table: "portal_trade_listings",
                columns: new[] { "Status", "ExpiresTicks" });

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_operations_ActorKey_RequestId",
                table: "portal_trade_operations",
                columns: new[] { "ActorKey", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_operations_ListingId",
                table: "portal_trade_operations",
                column: "ListingId");

            migrationBuilder.CreateIndex(
                name: "IX_portal_trade_operations_Status_LeaseUntilTicks_UpdatedTicks",
                table: "portal_trade_operations",
                columns: new[] { "Status", "LeaseUntilTicks", "UpdatedTicks" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "portal_trade_escrows");

            migrationBuilder.DropTable(
                name: "portal_trade_operations");

            migrationBuilder.DropTable(
                name: "portal_trade_policies");

            migrationBuilder.DropTable(
                name: "portal_trade_listings");
        }
    }
}
