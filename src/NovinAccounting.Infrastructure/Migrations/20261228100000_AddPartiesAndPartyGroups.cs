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

            migrationBuilder.AddColumn<bool>(
                name: "AllowCheckReceipt",
                table: "Customers",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "CreditLimitBehavior",
                table: "Customers",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Customers",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "PartyId",
                table: "Customers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Suppliers",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "PartyId",
                table: "Suppliers",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PartyId",
                table: "DocumentLines",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SellerPartyId",
                table: "SalesInvoices",
                type: "INTEGER",
                nullable: true);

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

            migrationBuilder.CreateIndex(
                name: "IX_Customers_PartyId",
                table: "Customers",
                column: "PartyId");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_PartyId",
                table: "Suppliers",
                column: "PartyId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentLines_PartyId",
                table: "DocumentLines",
                column: "PartyId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_SellerPartyId",
                table: "SalesInvoices",
                column: "SellerPartyId");

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Parties_PartyId",
                table: "Customers",
                column: "PartyId",
                principalTable: "Parties",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Suppliers_Parties_PartyId",
                table: "Suppliers",
                column: "PartyId",
                principalTable: "Parties",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_DocumentLines_Parties_PartyId",
                table: "DocumentLines",
                column: "PartyId",
                principalTable: "Parties",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_Parties_SellerPartyId",
                table: "SalesInvoices",
                column: "SellerPartyId",
                principalTable: "Parties",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Customers_Parties_PartyId",
                table: "Customers");

            migrationBuilder.DropForeignKey(
                name: "FK_Suppliers_Parties_PartyId",
                table: "Suppliers");

            migrationBuilder.DropForeignKey(
                name: "FK_DocumentLines_Parties_PartyId",
                table: "DocumentLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_Parties_SellerPartyId",
                table: "SalesInvoices");

            migrationBuilder.DropTable(
                name: "PartyBankAccounts");

            migrationBuilder.DropTable(
                name: "PartyPhones");

            migrationBuilder.DropTable(
                name: "Parties");

            migrationBuilder.DropTable(
                name: "PartyGroups");

            migrationBuilder.DropIndex(
                name: "IX_Customers_PartyId",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Suppliers_PartyId",
                table: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_DocumentLines_PartyId",
                table: "DocumentLines");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_SellerPartyId",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "AllowCheckReceipt",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CreditLimitBehavior",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PartyId",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "PartyId",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "PartyId",
                table: "DocumentLines");

            migrationBuilder.DropColumn(
                name: "SellerPartyId",
                table: "SalesInvoices");
        }
    }
}
