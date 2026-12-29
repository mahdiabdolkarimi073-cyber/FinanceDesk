using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentLinePartyIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CustomerId",
                table: "DocumentLines",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SupplierId",
                table: "DocumentLines",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentLines_CustomerId",
                table: "DocumentLines",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentLines_SupplierId",
                table: "DocumentLines",
                column: "SupplierId");

            migrationBuilder.AddForeignKey(
                name: "FK_DocumentLines_Customers_CustomerId",
                table: "DocumentLines",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_DocumentLines_Suppliers_SupplierId",
                table: "DocumentLines",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DocumentLines_Customers_CustomerId",
                table: "DocumentLines");

            migrationBuilder.DropForeignKey(
                name: "FK_DocumentLines_Suppliers_SupplierId",
                table: "DocumentLines");

            migrationBuilder.DropIndex(
                name: "IX_DocumentLines_CustomerId",
                table: "DocumentLines");

            migrationBuilder.DropIndex(
                name: "IX_DocumentLines_SupplierId",
                table: "DocumentLines");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "DocumentLines");

            migrationBuilder.DropColumn(
                name: "SupplierId",
                table: "DocumentLines");
        }
    }
}
