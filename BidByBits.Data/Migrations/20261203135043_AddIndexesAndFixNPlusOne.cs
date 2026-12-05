using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BidByBits.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIndexesAndFixNPlusOne : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Orders_CreatedAt",
                table: "Orders",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_Status",
                table: "Orders",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Items_AuctionEnd",
                table: "Items",
                column: "AuctionEnd",
                filter: "AuctionEnd IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Items_Condition",
                table: "Items",
                column: "Condition");

            migrationBuilder.CreateIndex(
                name: "IX_Items_CreatedAt",
                table: "Items",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Items_Status",
                table: "Items",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Items_Type",
                table: "Items",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "IX_Bids_PlacedAt",
                table: "Bids",
                column: "PlacedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_CreatedAt",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_Status",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Items_AuctionEnd",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_Items_Condition",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_Items_CreatedAt",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_Items_Status",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_Items_Type",
                table: "Items");

            migrationBuilder.DropIndex(
                name: "IX_Bids_PlacedAt",
                table: "Bids");
        }
    }
}
