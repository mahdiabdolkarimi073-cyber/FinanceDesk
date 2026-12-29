using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPartiesAndPartyGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = OFF;", suppressTransaction: true);

            migrationBuilder.CreateTable(
                name: "PartyGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartyGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Parties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    FirstName = table.Column<string>(type: "TEXT", nullable: true),
                    LastName = table.Column<string>(type: "TEXT", nullable: true),
                    CompanyName = table.Column<string>(type: "TEXT", nullable: true),
                    DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                    NationalId = table.Column<string>(type: "TEXT", nullable: true),
                    EconomicCode = table.Column<string>(type: "TEXT", nullable: true),
                    IsCustomer = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsSupplier = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsSeller = table.Column<bool>(type: "INTEGER", nullable: false),
                    PartyGroupId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    OpeningBalance = table.Column<decimal>(type: "TEXT", nullable: false),
                    OpeningBalanceNature = table.Column<int>(type: "INTEGER", nullable: false),
                    OpeningDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreditLimit = table.Column<decimal>(type: "TEXT", nullable: false),
                    CreditLimitBehavior = table.Column<int>(type: "INTEGER", nullable: false),
                    AllowCheckReceipt = table.Column<bool>(type: "INTEGER", nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: true),
                    Gender = table.Column<int>(type: "INTEGER", nullable: false),
                    BirthDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MarriageDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Address = table.Column<string>(type: "TEXT", nullable: true),
                    Province = table.Column<string>(type: "TEXT", nullable: true),
                    City = table.Column<string>(type: "TEXT", nullable: true),
                    PostalCode = table.Column<string>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parties", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Parties_PartyGroups_PartyGroupId",
                        column: x => x.PartyGroupId,
                        principalTable: "PartyGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PartyBankAccounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PartyId = table.Column<int>(type: "INTEGER", nullable: false),
                    BankName = table.Column<string>(type: "TEXT", nullable: false),
                    AccountNumber = table.Column<string>(type: "TEXT", nullable: false),
                    Iban = table.Column<string>(type: "TEXT", nullable: true),
                    CardNumber = table.Column<string>(type: "TEXT", nullable: true),
                    AccountHolderName = table.Column<string>(type: "TEXT", nullable: true),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartyBankAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartyBankAccounts_Parties_PartyId",
                        column: x => x.PartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PartyPhones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PartyId = table.Column<int>(type: "INTEGER", nullable: false),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    Number = table.Column<string>(type: "TEXT", nullable: false),
                    Label = table.Column<string>(type: "TEXT", nullable: true),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartyPhones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartyPhones_Parties_PartyId",
                        column: x => x.PartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PartyGroups_Code",
                table: "PartyGroups",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Parties_Code",
                table: "Parties",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Parties_DisplayName",
                table: "Parties",
                column: "DisplayName");

            migrationBuilder.CreateIndex(
                name: "IX_Parties_NationalId",
                table: "Parties",
                column: "NationalId");

            migrationBuilder.CreateIndex(
                name: "IX_Parties_PartyGroupId",
                table: "Parties",
                column: "PartyGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_PartyBankAccounts_PartyId",
                table: "PartyBankAccounts",
                column: "PartyId");

            migrationBuilder.CreateIndex(
                name: "IX_PartyPhones_Number",
                table: "PartyPhones",
                column: "Number");

            migrationBuilder.CreateIndex(
                name: "IX_PartyPhones_PartyId",
                table: "PartyPhones",
                column: "PartyId");

            migrationBuilder.Sql("""
                CREATE TABLE "__ef_new_Customers" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Customers" PRIMARY KEY AUTOINCREMENT,
                    "Code" TEXT NOT NULL,
                    "Name" TEXT NOT NULL,
                    "Phone" TEXT NULL,
                    "Address" TEXT NULL,
                    "EconomicCode" TEXT NULL,
                    "CreditLimit" TEXT NOT NULL,
                    "ReceivableAccountId" INTEGER NOT NULL,
                    "AllowCheckReceipt" INTEGER NOT NULL DEFAULT 1,
                    "CreditLimitBehavior" INTEGER NOT NULL DEFAULT 1,
                    "IsActive" INTEGER NOT NULL DEFAULT 1,
                    "PartyId" INTEGER NULL,
                    CONSTRAINT "FK_Customers_Accounts_ReceivableAccountId" FOREIGN KEY ("ReceivableAccountId") REFERENCES "Accounts" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_Customers_Parties_PartyId" FOREIGN KEY ("PartyId") REFERENCES "Parties" ("Id") ON DELETE SET NULL
                );
                INSERT INTO "__ef_new_Customers" ("Id", "Code", "Name", "Phone", "Address", "EconomicCode", "CreditLimit", "ReceivableAccountId", "AllowCheckReceipt", "CreditLimitBehavior", "IsActive", "PartyId")
                SELECT "Id", "Code", "Name", "Phone", "Address", "EconomicCode", "CreditLimit", "ReceivableAccountId", 1, 1, 1, NULL FROM "Customers";
                DROP TABLE "Customers";
                ALTER TABLE "__ef_new_Customers" RENAME TO "Customers";
                CREATE UNIQUE INDEX "IX_Customers_Code" ON "Customers" ("Code");
                CREATE INDEX "IX_Customers_PartyId" ON "Customers" ("PartyId");
                CREATE INDEX "IX_Customers_ReceivableAccountId" ON "Customers" ("ReceivableAccountId");

                CREATE TABLE "__ef_new_Suppliers" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Suppliers" PRIMARY KEY AUTOINCREMENT,
                    "Code" TEXT NOT NULL,
                    "Name" TEXT NOT NULL,
                    "Phone" TEXT NULL,
                    "Address" TEXT NULL,
                    "EconomicCode" TEXT NULL,
                    "PayableAccountId" INTEGER NOT NULL,
                    "IsActive" INTEGER NOT NULL DEFAULT 1,
                    "PartyId" INTEGER NULL,
                    CONSTRAINT "FK_Suppliers_Accounts_PayableAccountId" FOREIGN KEY ("PayableAccountId") REFERENCES "Accounts" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_Suppliers_Parties_PartyId" FOREIGN KEY ("PartyId") REFERENCES "Parties" ("Id") ON DELETE SET NULL
                );
                INSERT INTO "__ef_new_Suppliers" ("Id", "Code", "Name", "Phone", "Address", "EconomicCode", "PayableAccountId", "IsActive", "PartyId")
                SELECT "Id", "Code", "Name", "Phone", "Address", "EconomicCode", "PayableAccountId", 1, NULL FROM "Suppliers";
                DROP TABLE "Suppliers";
                ALTER TABLE "__ef_new_Suppliers" RENAME TO "Suppliers";
                CREATE UNIQUE INDEX "IX_Suppliers_Code" ON "Suppliers" ("Code");
                CREATE INDEX "IX_Suppliers_PartyId" ON "Suppliers" ("PartyId");
                CREATE INDEX "IX_Suppliers_PayableAccountId" ON "Suppliers" ("PayableAccountId");

                CREATE TABLE "__ef_new_DocumentLines" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_DocumentLines" PRIMARY KEY AUTOINCREMENT,
                    "DocumentId" INTEGER NOT NULL,
                    "AccountId" INTEGER NOT NULL,
                    "Description" TEXT NOT NULL,
                    "Debit" TEXT NOT NULL,
                    "Credit" TEXT NOT NULL,
                    "CustomerId" INTEGER NULL,
                    "SupplierId" INTEGER NULL,
                    "PartyId" INTEGER NULL,
                    CONSTRAINT "FK_DocumentLines_Accounts_AccountId" FOREIGN KEY ("AccountId") REFERENCES "Accounts" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_DocumentLines_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_DocumentLines_Documents_DocumentId" FOREIGN KEY ("DocumentId") REFERENCES "Documents" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_DocumentLines_Parties_PartyId" FOREIGN KEY ("PartyId") REFERENCES "Parties" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_DocumentLines_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id") ON DELETE SET NULL
                );
                INSERT INTO "__ef_new_DocumentLines" ("Id", "DocumentId", "AccountId", "Description", "Debit", "Credit", "CustomerId", "SupplierId", "PartyId")
                SELECT "Id", "DocumentId", "AccountId", "Description", "Debit", "Credit", "CustomerId", "SupplierId", NULL FROM "DocumentLines";
                DROP TABLE "DocumentLines";
                ALTER TABLE "__ef_new_DocumentLines" RENAME TO "DocumentLines";
                CREATE INDEX "IX_DocumentLines_AccountId" ON "DocumentLines" ("AccountId");
                CREATE INDEX "IX_DocumentLines_CustomerId" ON "DocumentLines" ("CustomerId");
                CREATE INDEX "IX_DocumentLines_DocumentId" ON "DocumentLines" ("DocumentId");
                CREATE INDEX "IX_DocumentLines_PartyId" ON "DocumentLines" ("PartyId");
                CREATE INDEX "IX_DocumentLines_SupplierId" ON "DocumentLines" ("SupplierId");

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
                    "SellerPartyId" INTEGER NULL,
                    CONSTRAINT "FK_SalesInvoices_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_SalesInvoices_Parties_SellerPartyId" FOREIGN KEY ("SellerPartyId") REFERENCES "Parties" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_SalesInvoices_SaleTypes_SaleTypeId" FOREIGN KEY ("SaleTypeId") REFERENCES "SaleTypes" ("Id") ON DELETE SET NULL
                );
                INSERT INTO "__ef_new_SalesInvoices" ("Id", "InvoiceNumber", "Date", "CustomerId", "Type", "Status", "CashAccountId", "FiscalYearId", "Discount", "TaxRate", "TaxAmount", "ShippingCost", "DiscountPercent", "SaleTypeId", "SellerPartyId")
                SELECT "Id", "InvoiceNumber", "Date", "CustomerId", "Type", "Status", "CashAccountId", "FiscalYearId", "Discount", "TaxRate", "TaxAmount", "ShippingCost", "DiscountPercent", "SaleTypeId", NULL FROM "SalesInvoices";
                DROP TABLE "SalesInvoices";
                ALTER TABLE "__ef_new_SalesInvoices" RENAME TO "SalesInvoices";
                CREATE INDEX "IX_SalesInvoices_CustomerId" ON "SalesInvoices" ("CustomerId");
                CREATE UNIQUE INDEX "IX_SalesInvoices_InvoiceNumber" ON "SalesInvoices" ("InvoiceNumber");
                CREATE INDEX "IX_SalesInvoices_SaleTypeId" ON "SalesInvoices" ("SaleTypeId");
                CREATE INDEX "IX_SalesInvoices_SellerPartyId" ON "SalesInvoices" ("SellerPartyId");
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = ON;", suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = OFF;", suppressTransaction: true);

            migrationBuilder.DropTable(
                name: "PartyBankAccounts");

            migrationBuilder.DropTable(
                name: "PartyPhones");

            migrationBuilder.DropTable(
                name: "Parties");

            migrationBuilder.DropTable(
                name: "PartyGroups");

            migrationBuilder.Sql("""
                CREATE TABLE "__ef_new_Customers" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Customers" PRIMARY KEY AUTOINCREMENT,
                    "Code" TEXT NOT NULL,
                    "Name" TEXT NOT NULL,
                    "Phone" TEXT NULL,
                    "Address" TEXT NULL,
                    "EconomicCode" TEXT NULL,
                    "CreditLimit" TEXT NOT NULL,
                    "ReceivableAccountId" INTEGER NOT NULL,
                    CONSTRAINT "FK_Customers_Accounts_ReceivableAccountId" FOREIGN KEY ("ReceivableAccountId") REFERENCES "Accounts" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__ef_new_Customers" ("Id", "Code", "Name", "Phone", "Address", "EconomicCode", "CreditLimit", "ReceivableAccountId")
                SELECT "Id", "Code", "Name", "Phone", "Address", "EconomicCode", "CreditLimit", "ReceivableAccountId" FROM "Customers";
                DROP TABLE "Customers";
                ALTER TABLE "__ef_new_Customers" RENAME TO "Customers";
                CREATE UNIQUE INDEX "IX_Customers_Code" ON "Customers" ("Code");
                CREATE INDEX "IX_Customers_ReceivableAccountId" ON "Customers" ("ReceivableAccountId");

                CREATE TABLE "__ef_new_Suppliers" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Suppliers" PRIMARY KEY AUTOINCREMENT,
                    "Code" TEXT NOT NULL,
                    "Name" TEXT NOT NULL,
                    "Phone" TEXT NULL,
                    "Address" TEXT NULL,
                    "EconomicCode" TEXT NULL,
                    "PayableAccountId" INTEGER NOT NULL,
                    CONSTRAINT "FK_Suppliers_Accounts_PayableAccountId" FOREIGN KEY ("PayableAccountId") REFERENCES "Accounts" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__ef_new_Suppliers" ("Id", "Code", "Name", "Phone", "Address", "EconomicCode", "PayableAccountId")
                SELECT "Id", "Code", "Name", "Phone", "Address", "EconomicCode", "PayableAccountId" FROM "Suppliers";
                DROP TABLE "Suppliers";
                ALTER TABLE "__ef_new_Suppliers" RENAME TO "Suppliers";
                CREATE UNIQUE INDEX "IX_Suppliers_Code" ON "Suppliers" ("Code");
                CREATE INDEX "IX_Suppliers_PayableAccountId" ON "Suppliers" ("PayableAccountId");

                CREATE TABLE "__ef_new_DocumentLines" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_DocumentLines" PRIMARY KEY AUTOINCREMENT,
                    "DocumentId" INTEGER NOT NULL,
                    "AccountId" INTEGER NOT NULL,
                    "Description" TEXT NOT NULL,
                    "Debit" TEXT NOT NULL,
                    "Credit" TEXT NOT NULL,
                    "CustomerId" INTEGER NULL,
                    "SupplierId" INTEGER NULL,
                    CONSTRAINT "FK_DocumentLines_Accounts_AccountId" FOREIGN KEY ("AccountId") REFERENCES "Accounts" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_DocumentLines_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_DocumentLines_Documents_DocumentId" FOREIGN KEY ("DocumentId") REFERENCES "Documents" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_DocumentLines_Suppliers_SupplierId" FOREIGN KEY ("SupplierId") REFERENCES "Suppliers" ("Id") ON DELETE SET NULL
                );
                INSERT INTO "__ef_new_DocumentLines" ("Id", "DocumentId", "AccountId", "Description", "Debit", "Credit", "CustomerId", "SupplierId")
                SELECT "Id", "DocumentId", "AccountId", "Description", "Debit", "Credit", "CustomerId", "SupplierId" FROM "DocumentLines";
                DROP TABLE "DocumentLines";
                ALTER TABLE "__ef_new_DocumentLines" RENAME TO "DocumentLines";
                CREATE INDEX "IX_DocumentLines_AccountId" ON "DocumentLines" ("AccountId");
                CREATE INDEX "IX_DocumentLines_CustomerId" ON "DocumentLines" ("CustomerId");
                CREATE INDEX "IX_DocumentLines_DocumentId" ON "DocumentLines" ("DocumentId");
                CREATE INDEX "IX_DocumentLines_SupplierId" ON "DocumentLines" ("SupplierId");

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
    }
}
