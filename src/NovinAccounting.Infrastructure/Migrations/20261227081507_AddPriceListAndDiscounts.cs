using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPriceListAndDiscounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = OFF;", suppressTransaction: true);

            migrationBuilder.AddColumn<int>(
                name: "SaleTypeId",
                table: "SalesInvoices",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AppliedDiscountRuleId",
                table: "SalesInvoiceLines",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AppliedDiscountTitle",
                table: "SalesInvoiceLines",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DiscountRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    ValueType = table.Column<int>(type: "INTEGER", nullable: false),
                    Value = table.Column<decimal>(type: "TEXT", nullable: false),
                    StartDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Priority = table.Column<int>(type: "INTEGER", nullable: false),
                    MinQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    MinLineAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    MinInvoiceAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TierBasis = table.Column<int>(type: "INTEGER", nullable: false),
                    ApplyToBasePrice = table.Column<bool>(type: "INTEGER", nullable: false),
                    ApplyToAllSaleTypes = table.Column<bool>(type: "INTEGER", nullable: false),
                    ApplyToAllCustomers = table.Column<bool>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SaleTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SlotNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiscountRuleCustomers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DiscountRuleId = table.Column<int>(type: "INTEGER", nullable: false),
                    CustomerId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountRuleCustomers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountRuleCustomers_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DiscountRuleCustomers_DiscountRules_DiscountRuleId",
                        column: x => x.DiscountRuleId,
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DiscountRuleProducts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DiscountRuleId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductId = table.Column<int>(type: "INTEGER", nullable: false),
                    StartDateOverride = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndDateOverride = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AllowedSaleTypeIds = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountRuleProducts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountRuleProducts_DiscountRules_DiscountRuleId",
                        column: x => x.DiscountRuleId,
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DiscountRuleProducts_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DiscountRuleTiers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DiscountRuleId = table.Column<int>(type: "INTEGER", nullable: false),
                    MinThreshold = table.Column<decimal>(type: "TEXT", nullable: false),
                    ValueType = table.Column<int>(type: "INTEGER", nullable: false),
                    Value = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountRuleTiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountRuleTiers_DiscountRules_DiscountRuleId",
                        column: x => x.DiscountRuleId,
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DiscountRuleSaleTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DiscountRuleId = table.Column<int>(type: "INTEGER", nullable: false),
                    SaleTypeId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountRuleSaleTypes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountRuleSaleTypes_DiscountRules_DiscountRuleId",
                        column: x => x.DiscountRuleId,
                        principalTable: "DiscountRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DiscountRuleSaleTypes_SaleTypes_SaleTypeId",
                        column: x => x.SaleTypeId,
                        principalTable: "SaleTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProductSalePrices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProductId = table.Column<int>(type: "INTEGER", nullable: false),
                    SaleTypeId = table.Column<int>(type: "INTEGER", nullable: false),
                    Price = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductSalePrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductSalePrices_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductSalePrices_SaleTypes_SaleTypeId",
                        column: x => x.SaleTypeId,
                        principalTable: "SaleTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleCustomers_CustomerId",
                table: "DiscountRuleCustomers",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleCustomers_DiscountRuleId_CustomerId",
                table: "DiscountRuleCustomers",
                columns: new[] { "DiscountRuleId", "CustomerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleProducts_DiscountRuleId_ProductId",
                table: "DiscountRuleProducts",
                columns: new[] { "DiscountRuleId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleProducts_ProductId",
                table: "DiscountRuleProducts",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRules_Code",
                table: "DiscountRules",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleSaleTypes_DiscountRuleId_SaleTypeId",
                table: "DiscountRuleSaleTypes",
                columns: new[] { "DiscountRuleId", "SaleTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleSaleTypes_SaleTypeId",
                table: "DiscountRuleSaleTypes",
                column: "SaleTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRuleTiers_DiscountRuleId",
                table: "DiscountRuleTiers",
                column: "DiscountRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductSalePrices_ProductId_SaleTypeId",
                table: "ProductSalePrices",
                columns: new[] { "ProductId", "SaleTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductSalePrices_SaleTypeId",
                table: "ProductSalePrices",
                column: "SaleTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleTypes_SlotNumber",
                table: "SaleTypes",
                column: "SlotNumber",
                unique: true);

            migrationBuilder.Sql("""
                CREATE TABLE "__ef_new_SalesInvoices" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_SalesInvoices" PRIMARY KEY AUTOINCREMENT,
                    "InvoiceNumber" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "CustomerId" INTEGER NOT NULL,
                    "Type" INTEGER NOT NULL,
                    "Status" INTEGER NOT NULL,
                    "CashAccountId" INTEGER NOT NULL,
                    "FiscalYearId" INTEGER NOT NULL,
                    "Discount" TEXT NOT NULL,
                    "TaxRate" TEXT NOT NULL,
                    "TaxAmount" TEXT NOT NULL,
                    "ShippingCost" TEXT NOT NULL,
                    "DiscountPercent" TEXT NOT NULL DEFAULT '0.0',
                    "SaleTypeId" INTEGER NULL,
                    CONSTRAINT "FK_SalesInvoices_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_SalesInvoices_SaleTypes_SaleTypeId" FOREIGN KEY ("SaleTypeId") REFERENCES "SaleTypes" ("Id") ON DELETE SET NULL
                );
                INSERT INTO "__ef_new_SalesInvoices" ("Id", "InvoiceNumber", "Date", "CustomerId", "Type", "Status", "CashAccountId", "FiscalYearId", "Discount", "TaxRate", "TaxAmount", "ShippingCost", "DiscountPercent", "SaleTypeId")
                SELECT "Id", "InvoiceNumber", "Date", "CustomerId", "Type", "Status", "CashAccountId", "FiscalYearId", "Discount", "TaxRate", "TaxAmount", "ShippingCost", "DiscountPercent", "SaleTypeId" FROM "SalesInvoices";
                DROP TABLE "SalesInvoices";
                ALTER TABLE "__ef_new_SalesInvoices" RENAME TO "SalesInvoices";
                CREATE INDEX "IX_SalesInvoices_CustomerId" ON "SalesInvoices" ("CustomerId");
                CREATE UNIQUE INDEX "IX_SalesInvoices_InvoiceNumber" ON "SalesInvoices" ("InvoiceNumber");
                CREATE INDEX "IX_SalesInvoices_SaleTypeId" ON "SalesInvoices" ("SaleTypeId");
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = ON;", suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = OFF;", suppressTransaction: true);

            migrationBuilder.DropTable(
                name: "DiscountRuleCustomers");

            migrationBuilder.DropTable(
                name: "DiscountRuleProducts");

            migrationBuilder.DropTable(
                name: "DiscountRuleSaleTypes");

            migrationBuilder.DropTable(
                name: "DiscountRuleTiers");

            migrationBuilder.DropTable(
                name: "ProductSalePrices");

            migrationBuilder.DropTable(
                name: "DiscountRules");

            migrationBuilder.DropTable(
                name: "SaleTypes");

            migrationBuilder.Sql("""
                CREATE TABLE "__ef_new_SalesInvoices" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_SalesInvoices" PRIMARY KEY AUTOINCREMENT,
                    "InvoiceNumber" INTEGER NOT NULL,
                    "Date" TEXT NOT NULL,
                    "CustomerId" INTEGER NOT NULL,
                    "Type" INTEGER NOT NULL,
                    "Status" INTEGER NOT NULL,
                    "CashAccountId" INTEGER NOT NULL,
                    "FiscalYearId" INTEGER NOT NULL,
                    "Discount" TEXT NOT NULL,
                    "TaxRate" TEXT NOT NULL,
                    "TaxAmount" TEXT NOT NULL,
                    "ShippingCost" TEXT NOT NULL,
                    "DiscountPercent" TEXT NOT NULL DEFAULT '0.0',
                    CONSTRAINT "FK_SalesInvoices_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__ef_new_SalesInvoices" ("Id", "InvoiceNumber", "Date", "CustomerId", "Type", "Status", "CashAccountId", "FiscalYearId", "Discount", "TaxRate", "TaxAmount", "ShippingCost", "DiscountPercent")
                SELECT "Id", "InvoiceNumber", "Date", "CustomerId", "Type", "Status", "CashAccountId", "FiscalYearId", "Discount", "TaxRate", "TaxAmount", "ShippingCost", "DiscountPercent" FROM "SalesInvoices";
                DROP TABLE "SalesInvoices";
                ALTER TABLE "__ef_new_SalesInvoices" RENAME TO "SalesInvoices";
                CREATE INDEX "IX_SalesInvoices_CustomerId" ON "SalesInvoices" ("CustomerId");
                CREATE UNIQUE INDEX "IX_SalesInvoices_InvoiceNumber" ON "SalesInvoices" ("InvoiceNumber");
                """);

            migrationBuilder.DropColumn(
                name: "AppliedDiscountRuleId",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "AppliedDiscountTitle",
                table: "SalesInvoiceLines");

            migrationBuilder.Sql("PRAGMA foreign_keys = ON;", suppressTransaction: true);
        }
    }
}
