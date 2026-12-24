using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DAL.Migrations
{
    /// <inheritdoc />
    public partial class SubscriptionFixes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Films_Tariffs_RequiredSubscriptionId",
                table: "Films");

            migrationBuilder.RenameColumn(
                name: "RequiredSubscriptionId",
                table: "Films",
                newName: "RequiredTariffId");

            migrationBuilder.RenameIndex(
                name: "IX_Films_RequiredSubscriptionId",
                table: "Films",
                newName: "IX_Films_RequiredTariffId");

            migrationBuilder.AddForeignKey(
                name: "FK_Films_Tariffs_RequiredTariffId",
                table: "Films",
                column: "RequiredTariffId",
                principalTable: "Tariffs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Films_Tariffs_RequiredTariffId",
                table: "Films");

            migrationBuilder.RenameColumn(
                name: "RequiredTariffId",
                table: "Films",
                newName: "RequiredSubscriptionId");

            migrationBuilder.RenameIndex(
                name: "IX_Films_RequiredTariffId",
                table: "Films",
                newName: "IX_Films_RequiredSubscriptionId");

            migrationBuilder.AddForeignKey(
                name: "FK_Films_Tariffs_RequiredSubscriptionId",
                table: "Films",
                column: "RequiredSubscriptionId",
                principalTable: "Tariffs",
                principalColumn: "Id");
        }
    }
}
