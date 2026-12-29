using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBanksAndReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BankId",
                table: "TreasuryAccounts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Iban",
                table: "TreasuryAccounts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardNumber",
                table: "TreasuryAccounts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BranchName",
                table: "TreasuryAccounts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccountHolderName",
                table: "TreasuryAccounts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "TreasuryAccounts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDefaultReceipt",
                table: "TreasuryAccounts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDefaultPayment",
                table: "TreasuryAccounts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceNumber",
                table: "Receipts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentPath",
                table: "Receipts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceNumber",
                table: "Payments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentPath",
                table: "Payments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Banks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    ShortName = table.Column<string>(type: "TEXT", nullable: true),
                    Website = table.Column<string>(type: "TEXT", nullable: true),
                    SupportPhone = table.Column<string>(type: "TEXT", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Banks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BankTransactions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TransactionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    CounterpartyTreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    Direction = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    PartyId = table.Column<int>(type: "INTEGER", nullable: true),
                    CustomerId = table.Column<int>(type: "INTEGER", nullable: true),
                    SupplierId = table.Column<int>(type: "INTEGER", nullable: true),
                    ExpenseCategoryId = table.Column<int>(type: "INTEGER", nullable: true),
                    AttachmentPath = table.Column<string>(type: "TEXT", nullable: true),
                    AccountingDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    RelatedTransactionId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReceiptId = table.Column<int>(type: "INTEGER", nullable: true),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: true),
                    ExpenseId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: true),
                    FiscalYearId = table.Column<int>(type: "INTEGER", nullable: false),
                    IsCancelled = table.Column<bool>(type: "INTEGER", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelReason = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankTransactions_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BankTransactions_ExpenseCategories_ExpenseCategoryId",
                        column: x => x.ExpenseCategoryId,
                        principalTable: "ExpenseCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BankTransactions_Parties_PartyId",
                        column: x => x.PartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BankTransactions_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BankTransactions_TreasuryAccounts_CounterpartyTreasuryAccountId",
                        column: x => x.CounterpartyTreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BankTransactions_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CheckStatusHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FromStatus = table.Column<int>(type: "INTEGER", nullable: true),
                    ToStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    AccountingDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckStatusHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CheckStatusHistories_Checks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "Checks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CheckStatusHistories_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "BankReconciliationEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    StatementDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    Direction = table.Column<int>(type: "INTEGER", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    MatchedBankTransactionId = table.Column<int>(type: "INTEGER", nullable: true),
                    MatchedDocumentLineId = table.Column<int>(type: "INTEGER", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ReviewedNote = table.Column<string>(type: "TEXT", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReviewedBy = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankReconciliationEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankReconciliationEntries_BankTransactions_MatchedBankTransactionId",
                        column: x => x.MatchedBankTransactionId,
                        principalTable: "BankTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BankReconciliationEntries_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Banks_Code",
                table: "Banks",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Banks_Name",
                table: "Banks",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TreasuryAccounts_BankId",
                table: "TreasuryAccounts",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_AccountingDocumentId",
                table: "BankTransactions",
                column: "AccountingDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_CheckId",
                table: "BankTransactions",
                column: "CheckId");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_CounterpartyTreasuryAccountId",
                table: "BankTransactions",
                column: "CounterpartyTreasuryAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_CustomerId",
                table: "BankTransactions",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_Date",
                table: "BankTransactions",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_ExpenseCategoryId",
                table: "BankTransactions",
                column: "ExpenseCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_PartyId",
                table: "BankTransactions",
                column: "PartyId");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_ReferenceNumber",
                table: "BankTransactions",
                column: "ReferenceNumber");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_SupplierId",
                table: "BankTransactions",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_TransactionNumber",
                table: "BankTransactions",
                column: "TransactionNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_TreasuryAccountId",
                table: "BankTransactions",
                column: "TreasuryAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckStatusHistories_CheckId",
                table: "CheckStatusHistories",
                column: "CheckId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckStatusHistories_TreasuryAccountId",
                table: "CheckStatusHistories",
                column: "TreasuryAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_BankReconciliationEntries_MatchedBankTransactionId",
                table: "BankReconciliationEntries",
                column: "MatchedBankTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_BankReconciliationEntries_StatementDate",
                table: "BankReconciliationEntries",
                column: "StatementDate");

            migrationBuilder.CreateIndex(
                name: "IX_BankReconciliationEntries_Status",
                table: "BankReconciliationEntries",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_BankReconciliationEntries_TreasuryAccountId",
                table: "BankReconciliationEntries",
                column: "TreasuryAccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_TreasuryAccounts_Banks_BankId",
                table: "TreasuryAccounts",
                column: "BankId",
                principalTable: "Banks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TreasuryAccounts_Banks_BankId",
                table: "TreasuryAccounts");

            migrationBuilder.DropTable(
                name: "BankReconciliationEntries");

            migrationBuilder.DropTable(
                name: "CheckStatusHistories");

            migrationBuilder.DropTable(
                name: "BankTransactions");

            migrationBuilder.DropTable(
                name: "Banks");

            migrationBuilder.DropIndex(
                name: "IX_TreasuryAccounts_BankId",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "BankId",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "Iban",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "CardNumber",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "BranchName",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "AccountHolderName",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "IsDefaultReceipt",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "IsDefaultPayment",
                table: "TreasuryAccounts");

            migrationBuilder.DropColumn(
                name: "ReferenceNumber",
                table: "Receipts");

            migrationBuilder.DropColumn(
                name: "AttachmentPath",
                table: "Receipts");

            migrationBuilder.DropColumn(
                name: "ReferenceNumber",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "AttachmentPath",
                table: "Payments");
        }
    }
}
