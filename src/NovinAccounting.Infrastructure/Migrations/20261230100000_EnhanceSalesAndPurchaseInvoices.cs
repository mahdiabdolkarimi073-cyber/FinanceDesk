using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnhanceSalesAndPurchaseInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SalesInvoices additive columns
            migrationBuilder.AddColumn<int>(
                name: "WarehouseId",
                table: "SalesInvoices",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DutiesRate",
                table: "SalesInvoices",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DutiesAmount",
                table: "SalesInvoices",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherCharges",
                table: "SalesInvoices",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "SalesInvoices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AccountingDocumentId",
                table: "SalesInvoices",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAt",
                table: "SalesInvoices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "SalesInvoices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "SalesInvoices",
                type: "TEXT",
                nullable: true);

            // PurchaseInvoices additive columns
            migrationBuilder.AddColumn<int>(
                name: "WarehouseId",
                table: "PurchaseInvoices",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierInvoiceNumber",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SupplierInvoiceDate",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DutiesRate",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DutiesAmount",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OtherCharges",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AccountingDocumentId",
                table: "PurchaseInvoices",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAt",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "PurchaseInvoices",
                type: "TEXT",
                nullable: true);

            // SalesReturns & PurchaseReturns duties columns
            migrationBuilder.AddColumn<decimal>(
                name: "DutiesRate",
                table: "SalesReturns",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DutiesAmount",
                table: "SalesReturns",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DutiesRate",
                table: "PurchaseReturns",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DutiesAmount",
                table: "PurchaseReturns",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            // PurchaseInvoiceSettlements table
            migrationBuilder.CreateTable(
                name: "PurchaseInvoiceSettlements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PurchaseInvoiceId = table.Column<int>(type: "INTEGER", nullable: false),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckNumber = table.Column<string>(type: "TEXT", nullable: true),
                    BankName = table.Column<string>(type: "TEXT", nullable: true),
                    CheckDueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseInvoiceSettlements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceSettlements_Checks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "Checks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceSettlements_PurchaseInvoices_PurchaseInvoiceId",
                        column: x => x.PurchaseInvoiceId,
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PurchaseInvoiceSettlements_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_WarehouseId",
                table: "SalesInvoices",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoices_WarehouseId",
                table: "PurchaseInvoices",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceSettlements_CheckId",
                table: "PurchaseInvoiceSettlements",
                column: "CheckId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceSettlements_PurchaseInvoiceId",
                table: "PurchaseInvoiceSettlements",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseInvoiceSettlements_TreasuryAccountId",
                table: "PurchaseInvoiceSettlements",
                column: "TreasuryAccountId");

            // Note: SQLite ALTER TABLE does not support adding FK constraints retroactively without rebuilding tables,
            // so existing SalesInvoices/PurchaseInvoices rows are preserved untouched and EF Core maintains referential integrity in app services.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PurchaseInvoiceSettlements");

            migrationBuilder.DropIndex(name: "IX_SalesInvoices_WarehouseId", table: "SalesInvoices");
            migrationBuilder.DropIndex(name: "IX_PurchaseInvoices_WarehouseId", table: "PurchaseInvoices");

            migrationBuilder.DropColumn(name: "WarehouseId", table: "SalesInvoices");
            migrationBuilder.DropColumn(name: "DutiesRate", table: "SalesInvoices");
            migrationBuilder.DropColumn(name: "DutiesAmount", table: "SalesInvoices");
            migrationBuilder.DropColumn(name: "OtherCharges", table: "SalesInvoices");
            migrationBuilder.DropColumn(name: "Notes", table: "SalesInvoices");
            migrationBuilder.DropColumn(name: "AccountingDocumentId", table: "SalesInvoices");
            migrationBuilder.DropColumn(name: "ConfirmedAt", table: "SalesInvoices");
            migrationBuilder.DropColumn(name: "CancelledAt", table: "SalesInvoices");
            migrationBuilder.DropColumn(name: "CancelReason", table: "SalesInvoices");

            migrationBuilder.DropColumn(name: "WarehouseId", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "SupplierInvoiceNumber", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "SupplierInvoiceDate", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "DutiesRate", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "DutiesAmount", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "OtherCharges", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "Notes", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "AccountingDocumentId", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "ConfirmedAt", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "CancelledAt", table: "PurchaseInvoices");
            migrationBuilder.DropColumn(name: "CancelReason", table: "PurchaseInvoices");

            migrationBuilder.DropColumn(name: "DutiesRate", table: "SalesReturns");
            migrationBuilder.DropColumn(name: "DutiesAmount", table: "SalesReturns");
            migrationBuilder.DropColumn(name: "DutiesRate", table: "PurchaseReturns");
            migrationBuilder.DropColumn(name: "DutiesAmount", table: "PurchaseReturns");
        }
    }
}
