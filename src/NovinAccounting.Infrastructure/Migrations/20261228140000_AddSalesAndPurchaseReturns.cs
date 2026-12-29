using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesAndPurchaseReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = OFF;", suppressTransaction: true);

            migrationBuilder.CreateTable(
                name: "Warehouses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    IsScrapWarehouse = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Warehouses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScrapInventoryEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    WarehouseId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductId = table.Column<int>(type: "INTEGER", nullable: false),
                    Condition = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    UnitCost = table.Column<decimal>(type: "TEXT", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    ReferenceType = table.Column<string>(type: "TEXT", nullable: true),
                    ReferenceId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsReversed = table.Column<bool>(type: "INTEGER", nullable: false),
                    ReversedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScrapInventoryEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScrapInventoryEntries_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScrapInventoryEntries_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesReturns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ReturnNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CustomerId = table.Column<int>(type: "INTEGER", nullable: false),
                    SalesInvoiceId = table.Column<int>(type: "INTEGER", nullable: false),
                    WarehouseId = table.Column<int>(type: "INTEGER", nullable: false),
                    FiscalYearId = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    DiscountPercent = table.Column<decimal>(type: "TEXT", nullable: false),
                    Discount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TaxRate = table.Column<decimal>(type: "TEXT", nullable: false),
                    TaxAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    ShippingRefund = table.Column<decimal>(type: "TEXT", nullable: false),
                    AccountingDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ConfirmedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesReturns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesReturns_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesReturns_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesReturns_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseReturns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ReturnNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SupplierId = table.Column<int>(type: "INTEGER", nullable: false),
                    PurchaseInvoiceId = table.Column<int>(type: "INTEGER", nullable: false),
                    WarehouseId = table.Column<int>(type: "INTEGER", nullable: false),
                    FiscalYearId = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    DiscountPercent = table.Column<decimal>(type: "TEXT", nullable: false),
                    Discount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TaxRate = table.Column<decimal>(type: "TEXT", nullable: false),
                    TaxAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    ShippingRefund = table.Column<decimal>(type: "TEXT", nullable: false),
                    AccountingDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ConfirmedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReturns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_PurchaseInvoices_PurchaseInvoiceId",
                        column: x => x.PurchaseInvoiceId,
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturns_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesReturnLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SalesReturnId = table.Column<int>(type: "INTEGER", nullable: false),
                    SalesInvoiceLineId = table.Column<int>(type: "INTEGER", nullable: true),
                    ProductId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                    DiscountPercent = table.Column<decimal>(type: "TEXT", nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    UnitCost = table.Column<decimal>(type: "TEXT", nullable: false),
                    Condition = table.Column<int>(type: "INTEGER", nullable: false),
                    WarehouseId = table.Column<int>(type: "INTEGER", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesReturnLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesReturnLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesReturnLines_SalesReturns_SalesReturnId",
                        column: x => x.SalesReturnId,
                        principalTable: "SalesReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesReturnLines_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SalesReturnSettlements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SalesReturnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: true),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckNumber = table.Column<string>(type: "TEXT", nullable: true),
                    BankName = table.Column<string>(type: "TEXT", nullable: true),
                    CheckDueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesReturnSettlements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesReturnSettlements_Checks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "Checks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SalesReturnSettlements_SalesReturns_SalesReturnId",
                        column: x => x.SalesReturnId,
                        principalTable: "SalesReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SalesReturnSettlements_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseReturnLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PurchaseReturnId = table.Column<int>(type: "INTEGER", nullable: false),
                    PurchaseInvoiceLineId = table.Column<int>(type: "INTEGER", nullable: true),
                    ProductId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                    DiscountPercent = table.Column<decimal>(type: "TEXT", nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    AllocatedInvoiceDiscount = table.Column<decimal>(type: "TEXT", nullable: false),
                    AllocatedFreight = table.Column<decimal>(type: "TEXT", nullable: false),
                    Condition = table.Column<int>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReturnLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnLines_PurchaseReturns_PurchaseReturnId",
                        column: x => x.PurchaseReturnId,
                        principalTable: "PurchaseReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseReturnSettlements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PurchaseReturnId = table.Column<int>(type: "INTEGER", nullable: false),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReceiptId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckNumber = table.Column<string>(type: "TEXT", nullable: true),
                    BankName = table.Column<string>(type: "TEXT", nullable: true),
                    CheckDueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReturnSettlements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnSettlements_Checks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "Checks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnSettlements_PurchaseReturns_PurchaseReturnId",
                        column: x => x.PurchaseReturnId,
                        principalTable: "PurchaseReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PurchaseReturnSettlements_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_Code",
                table: "Warehouses",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScrapInventoryEntries_ProductId",
                table: "ScrapInventoryEntries",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapInventoryEntries_ReferenceType_ReferenceId",
                table: "ScrapInventoryEntries",
                columns: new[] { "ReferenceType", "ReferenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_ScrapInventoryEntries_WarehouseId",
                table: "ScrapInventoryEntries",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_CustomerId",
                table: "SalesReturns",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_ReturnNumber",
                table: "SalesReturns",
                column: "ReturnNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_SalesInvoiceId",
                table: "SalesReturns",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturns_WarehouseId",
                table: "SalesReturns",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnLines_ProductId",
                table: "SalesReturnLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnLines_SalesReturnId",
                table: "SalesReturnLines",
                column: "SalesReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnLines_WarehouseId",
                table: "SalesReturnLines",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnSettlements_CheckId",
                table: "SalesReturnSettlements",
                column: "CheckId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnSettlements_SalesReturnId",
                table: "SalesReturnSettlements",
                column: "SalesReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesReturnSettlements_TreasuryAccountId",
                table: "SalesReturnSettlements",
                column: "TreasuryAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_PurchaseInvoiceId",
                table: "PurchaseReturns",
                column: "PurchaseInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_ReturnNumber",
                table: "PurchaseReturns",
                column: "ReturnNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_SupplierId",
                table: "PurchaseReturns",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturns_WarehouseId",
                table: "PurchaseReturns",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnLines_ProductId",
                table: "PurchaseReturnLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnLines_PurchaseReturnId",
                table: "PurchaseReturnLines",
                column: "PurchaseReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnSettlements_CheckId",
                table: "PurchaseReturnSettlements",
                column: "CheckId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnSettlements_PurchaseReturnId",
                table: "PurchaseReturnSettlements",
                column: "PurchaseReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReturnSettlements_TreasuryAccountId",
                table: "PurchaseReturnSettlements",
                column: "TreasuryAccountId");

            migrationBuilder.Sql("""
                CREATE TABLE "__ef_new_Receipts" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Receipts" PRIMARY KEY AUTOINCREMENT,
                    "ReceiptNumber" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "TreasuryAccountId" INTEGER NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "Type" INTEGER NOT NULL,
                    "Description" TEXT NOT NULL,
                    "CustomerId" INTEGER NULL,
                    "SalesInvoiceId" INTEGER NULL,
                    "CheckId" INTEGER NULL,
                    "FiscalYearId" INTEGER NOT NULL,
                    "SupplierId" INTEGER NULL,
                    "PurchaseReturnId" INTEGER NULL,
                    "IsCancelled" INTEGER NOT NULL DEFAULT 0,
                    CONSTRAINT "FK_Receipts_Checks_CheckId" FOREIGN KEY ("CheckId") REFERENCES "Checks" ("Id"),
                    CONSTRAINT "FK_Receipts_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id"),
                    CONSTRAINT "FK_Receipts_SalesInvoices_SalesInvoiceId" FOREIGN KEY ("SalesInvoiceId") REFERENCES "SalesInvoices" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_Receipts_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_Receipts_TreasuryAccounts_TreasuryAccountId" FOREIGN KEY ("TreasuryAccountId") REFERENCES "TreasuryAccounts" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__ef_new_Receipts" ("Id", "ReceiptNumber", "Date", "TreasuryAccountId", "Amount", "Type", "Description", "CustomerId", "SalesInvoiceId", "CheckId", "FiscalYearId", "SupplierId", "PurchaseReturnId", "IsCancelled")
                SELECT "Id", "ReceiptNumber", "Date", "TreasuryAccountId", "Amount", "Type", "Description", "CustomerId", "SalesInvoiceId", "CheckId", "FiscalYearId", NULL, NULL, 0 FROM "Receipts";
                DROP TABLE "Receipts";
                ALTER TABLE "__ef_new_Receipts" RENAME TO "Receipts";
                CREATE INDEX "IX_Receipts_CheckId" ON "Receipts" ("CheckId");
                CREATE INDEX "IX_Receipts_CustomerId" ON "Receipts" ("CustomerId");
                CREATE INDEX "IX_Receipts_PurchaseReturnId" ON "Receipts" ("PurchaseReturnId");
                CREATE UNIQUE INDEX "IX_Receipts_ReceiptNumber" ON "Receipts" ("ReceiptNumber");
                CREATE INDEX "IX_Receipts_SalesInvoiceId" ON "Receipts" ("SalesInvoiceId");
                CREATE INDEX "IX_Receipts_SupplierId" ON "Receipts" ("SupplierId");
                CREATE INDEX "IX_Receipts_TreasuryAccountId" ON "Receipts" ("TreasuryAccountId");

                CREATE TABLE "__ef_new_Payments" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Payments" PRIMARY KEY AUTOINCREMENT,
                    "PaymentNumber" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "TreasuryAccountId" INTEGER NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "Type" INTEGER NOT NULL,
                    "Description" TEXT NOT NULL,
                    "SupplierId" INTEGER NULL,
                    "PurchaseInvoiceId" INTEGER NULL,
                    "FiscalYearId" INTEGER NOT NULL,
                    "CustomerId" INTEGER NULL,
                    "SalesReturnId" INTEGER NULL,
                    "IsCancelled" INTEGER NOT NULL DEFAULT 0,
                    CONSTRAINT "FK_Payments_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_Payments_PurchaseInvoices_PurchaseInvoiceId" FOREIGN KEY ("PurchaseInvoiceId") REFERENCES "PurchaseInvoices" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_Payments_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id"),
                    CONSTRAINT "FK_Payments_TreasuryAccounts_TreasuryAccountId" FOREIGN KEY ("TreasuryAccountId") REFERENCES "TreasuryAccounts" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__ef_new_Payments" ("Id", "PaymentNumber", "Date", "TreasuryAccountId", "Amount", "Type", "Description", "SupplierId", "PurchaseInvoiceId", "FiscalYearId", "CustomerId", "SalesReturnId", "IsCancelled")
                SELECT "Id", "PaymentNumber", "Date", "TreasuryAccountId", "Amount", "Type", "Description", "SupplierId", "PurchaseInvoiceId", "FiscalYearId", NULL, NULL, 0 FROM "Payments";
                DROP TABLE "Payments";
                ALTER TABLE "__ef_new_Payments" RENAME TO "Payments";
                CREATE INDEX "IX_Payments_CustomerId" ON "Payments" ("CustomerId");
                CREATE UNIQUE INDEX "IX_Payments_PaymentNumber" ON "Payments" ("PaymentNumber");
                CREATE INDEX "IX_Payments_PurchaseInvoiceId" ON "Payments" ("PurchaseInvoiceId");
                CREATE INDEX "IX_Payments_SalesReturnId" ON "Payments" ("SalesReturnId");
                CREATE INDEX "IX_Payments_SupplierId" ON "Payments" ("SupplierId");
                CREATE INDEX "IX_Payments_TreasuryAccountId" ON "Payments" ("TreasuryAccountId");
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = ON;", suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = OFF;", suppressTransaction: true);

            migrationBuilder.DropTable(
                name: "PurchaseReturnLines");

            migrationBuilder.DropTable(
                name: "PurchaseReturnSettlements");

            migrationBuilder.DropTable(
                name: "SalesReturnLines");

            migrationBuilder.DropTable(
                name: "SalesReturnSettlements");

            migrationBuilder.DropTable(
                name: "ScrapInventoryEntries");

            migrationBuilder.DropTable(
                name: "PurchaseReturns");

            migrationBuilder.DropTable(
                name: "SalesReturns");

            migrationBuilder.DropTable(
                name: "Warehouses");

            migrationBuilder.Sql("""
                CREATE TABLE "__ef_new_Receipts" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Receipts" PRIMARY KEY AUTOINCREMENT,
                    "ReceiptNumber" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "TreasuryAccountId" INTEGER NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "Type" INTEGER NOT NULL,
                    "Description" TEXT NOT NULL,
                    "CustomerId" INTEGER NULL,
                    "SalesInvoiceId" INTEGER NULL,
                    "CheckId" INTEGER NULL,
                    "FiscalYearId" INTEGER NOT NULL,
                    CONSTRAINT "FK_Receipts_Checks_CheckId" FOREIGN KEY ("CheckId") REFERENCES "Checks" ("Id"),
                    CONSTRAINT "FK_Receipts_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id"),
                    CONSTRAINT "FK_Receipts_SalesInvoices_SalesInvoiceId" FOREIGN KEY ("SalesInvoiceId") REFERENCES "SalesInvoices" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_Receipts_TreasuryAccounts_TreasuryAccountId" FOREIGN KEY ("TreasuryAccountId") REFERENCES "TreasuryAccounts" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__ef_new_Receipts" ("Id", "ReceiptNumber", "Date", "TreasuryAccountId", "Amount", "Type", "Description", "CustomerId", "SalesInvoiceId", "CheckId", "FiscalYearId")
                SELECT "Id", "ReceiptNumber", "Date", "TreasuryAccountId", "Amount", "Type", "Description", "CustomerId", "SalesInvoiceId", "CheckId", "FiscalYearId" FROM "Receipts";
                DROP TABLE "Receipts";
                ALTER TABLE "__ef_new_Receipts" RENAME TO "Receipts";
                CREATE INDEX "IX_Receipts_CheckId" ON "Receipts" ("CheckId");
                CREATE INDEX "IX_Receipts_CustomerId" ON "Receipts" ("CustomerId");
                CREATE UNIQUE INDEX "IX_Receipts_ReceiptNumber" ON "Receipts" ("ReceiptNumber");
                CREATE INDEX "IX_Receipts_SalesInvoiceId" ON "Receipts" ("SalesInvoiceId");
                CREATE INDEX "IX_Receipts_TreasuryAccountId" ON "Receipts" ("TreasuryAccountId");

                CREATE TABLE "__ef_new_Payments" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Payments" PRIMARY KEY AUTOINCREMENT,
                    "PaymentNumber" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "TreasuryAccountId" INTEGER NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "Type" INTEGER NOT NULL,
                    "Description" TEXT NOT NULL,
                    "SupplierId" INTEGER NULL,
                    "PurchaseInvoiceId" INTEGER NULL,
                    "FiscalYearId" INTEGER NOT NULL,
                    CONSTRAINT "FK_Payments_PurchaseInvoices_PurchaseInvoiceId" FOREIGN KEY ("PurchaseInvoiceId") REFERENCES "PurchaseInvoices" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_Payments_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id"),
                    CONSTRAINT "FK_Payments_TreasuryAccounts_TreasuryAccountId" FOREIGN KEY ("TreasuryAccountId") REFERENCES "TreasuryAccounts" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__ef_new_Payments" ("Id", "PaymentNumber", "Date", "TreasuryAccountId", "Amount", "Type", "Description", "SupplierId", "PurchaseInvoiceId", "FiscalYearId")
                SELECT "Id", "PaymentNumber", "Date", "TreasuryAccountId", "Amount", "Type", "Description", "SupplierId", "PurchaseInvoiceId", "FiscalYearId" FROM "Payments";
                DROP TABLE "Payments";
                ALTER TABLE "__ef_new_Payments" RENAME TO "Payments";
                CREATE UNIQUE INDEX "IX_Payments_PaymentNumber" ON "Payments" ("PaymentNumber");
                CREATE INDEX "IX_Payments_PurchaseInvoiceId" ON "Payments" ("PurchaseInvoiceId");
                CREATE INDEX "IX_Payments_SupplierId" ON "Payments" ("SupplierId");
                CREATE INDEX "IX_Payments_TreasuryAccountId" ON "Payments" ("TreasuryAccountId");
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = ON;", suppressTransaction: true);
        }
    }
}
