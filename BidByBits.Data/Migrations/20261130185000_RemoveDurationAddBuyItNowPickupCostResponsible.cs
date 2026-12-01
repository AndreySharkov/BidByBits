using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BidByBits.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveDurationAddBuyItNowPickupCostResponsible : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Drop Duration column
            migrationBuilder.DropColumn(
                name: "Duration",
                table: "Items");

            // Add new columns
            migrationBuilder.AddColumn<bool>(
                name: "BuyItNowEnabled",
                table: "Items",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PickupLocation",
                table: "Items",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShippingCostResponsible",
                table: "Items",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShippingCostResponsible",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "PickupLocation",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "BuyItNowEnabled",
                table: "Items");

            migrationBuilder.AddColumn<int>(
                name: "Duration",
                table: "Items",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }
    }
}
