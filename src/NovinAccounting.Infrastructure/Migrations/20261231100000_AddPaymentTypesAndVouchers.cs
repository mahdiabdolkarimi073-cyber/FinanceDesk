using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentTypesAndVouchers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. PaymentOperationTypes table
            migrationBuilder.CreateTable(
                name: "PaymentOperationTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Category = table.Column<int>(type: "INTEGER", nullable: false),
                    Nature = table.Column<int>(type: "INTEGER", nullable: false),
                    IsExpense = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsAsset = table.Column<bool>(type: "INTEGER", nullable: false),
                    LedgerAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    DetailPartyId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsSystem = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentOperationTypes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentOperationTypes_Accounts_LedgerAccountId",
                        column: x => x.LedgerAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PaymentOperationTypes_Parties_DetailPartyId",
                        column: x => x.DetailPartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            // 2. Additive columns on Receipts
            migrationBuilder.AddColumn<int>(name: "OperationTypeId", table: "Receipts", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<int>(name: "PartyId", table: "Receipts", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<int>(name: "CounterpartyTreasuryAccountId", table: "Receipts", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<int>(name: "AccountingDocumentId", table: "Receipts", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<string>(name: "TransferGroupId", table: "Receipts", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<string>(name: "IdempotencyKey", table: "Receipts", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CreatedBy", table: "Receipts", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "CreatedAt", table: "Receipts", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "CancelledAt", table: "Receipts", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CancelReason", table: "Receipts", type: "TEXT", nullable: true);

            // 3. Additive columns on Payments
            migrationBuilder.AddColumn<int>(name: "OperationTypeId", table: "Payments", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<int>(name: "PartyId", table: "Payments", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "DiscountAmount", table: "Payments", type: "TEXT", nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "BankFeeAmount", table: "Payments", type: "TEXT", nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<int>(name: "CounterpartyTreasuryAccountId", table: "Payments", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<int>(name: "AccountingDocumentId", table: "Payments", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<string>(name: "TransferGroupId", table: "Payments", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<string>(name: "IdempotencyKey", table: "Payments", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CreatedBy", table: "Payments", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "CreatedAt", table: "Payments", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "CancelledAt", table: "Payments", type: "TEXT", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CancelReason", table: "Payments", type: "TEXT", nullable: true);

            // 4. ReceiptVoucherLines table
            migrationBuilder.CreateTable(
                name: "ReceiptVoucherLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ReceiptId = table.Column<int>(type: "INTEGER", nullable: false),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: true),
                    PosTerminalId = table.Column<int>(type: "INTEGER", nullable: true),
                    PosTransactionId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    SlipNumber = table.Column<string>(type: "TEXT", nullable: true),
                    SlipDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    BankName = table.Column<string>(type: "TEXT", nullable: true),
                    BranchName = table.Column<string>(type: "TEXT", nullable: true),
                    AccountHolderName = table.Column<string>(type: "TEXT", nullable: true),
                    DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReceiptVoucherLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReceiptVoucherLines_Checks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "Checks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ReceiptVoucherLines_PosTerminals_PosTerminalId",
                        column: x => x.PosTerminalId,
                        principalTable: "PosTerminals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ReceiptVoucherLines_PosTransactions_PosTransactionId",
                        column: x => x.PosTransactionId,
                        principalTable: "PosTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ReceiptVoucherLines_Receipts_ReceiptId",
                        column: x => x.ReceiptId,
                        principalTable: "Receipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReceiptVoucherLines_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            // 5. PaymentVoucherLines table
            migrationBuilder.CreateTable(
                name: "PaymentVoucherLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsEndorsedCheck = table.Column<bool>(type: "INTEGER", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    TransferDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    BankName = table.Column<string>(type: "TEXT", nullable: true),
                    BranchName = table.Column<string>(type: "TEXT", nullable: true),
                    AccountHolderName = table.Column<string>(type: "TEXT", nullable: true),
                    DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentVoucherLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentVoucherLines_Checks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "Checks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PaymentVoucherLines_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PaymentVoucherLines_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            // 6. VoucherAllocations table
            migrationBuilder.CreateTable(
                name: "VoucherAllocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ReceiptId = table.Column<int>(type: "INTEGER", nullable: true),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: true),
                    SalesInvoiceId = table.Column<int>(type: "INTEGER", nullable: true),
                    PurchaseInvoiceId = table.Column<int>(type: "INTEGER", nullable: true),
                    SalesReturnId = table.Column<int>(type: "INTEGER", nullable: true),
                    PurchaseReturnId = table.Column<int>(type: "INTEGER", nullable: true),
                    AllocatedAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoucherAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_PurchaseInvoices_PurchaseInvoiceId",
                        column: x => x.PurchaseInvoiceId,
                        principalTable: "PurchaseInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_PurchaseReturns_PurchaseReturnId",
                        column: x => x.PurchaseReturnId,
                        principalTable: "PurchaseReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_Receipts_ReceiptId",
                        column: x => x.ReceiptId,
                        principalTable: "Receipts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_SalesInvoices_SalesInvoiceId",
                        column: x => x.SalesInvoiceId,
                        principalTable: "SalesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_VoucherAllocations_SalesReturns_SalesReturnId",
                        column: x => x.SalesReturnId,
                        principalTable: "SalesReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            // 7. Indexes
            migrationBuilder.CreateIndex(name: "IX_PaymentOperationTypes_Category", table: "PaymentOperationTypes", column: "Category");
            migrationBuilder.CreateIndex(name: "IX_PaymentOperationTypes_Code", table: "PaymentOperationTypes", column: "Code", unique: true);
            migrationBuilder.CreateIndex(name: "IX_PaymentOperationTypes_DetailPartyId", table: "PaymentOperationTypes", column: "DetailPartyId");
            migrationBuilder.CreateIndex(name: "IX_PaymentOperationTypes_LedgerAccountId", table: "PaymentOperationTypes", column: "LedgerAccountId");

            migrationBuilder.CreateIndex(name: "IX_Receipts_OperationTypeId", table: "Receipts", column: "OperationTypeId");
            migrationBuilder.CreateIndex(name: "IX_Receipts_PartyId", table: "Receipts", column: "PartyId");
            migrationBuilder.CreateIndex(name: "IX_Receipts_TransferGroupId", table: "Receipts", column: "TransferGroupId");
            migrationBuilder.CreateIndex(name: "IX_Receipts_IdempotencyKey", table: "Receipts", column: "IdempotencyKey");

            migrationBuilder.CreateIndex(name: "IX_Payments_OperationTypeId", table: "Payments", column: "OperationTypeId");
            migrationBuilder.CreateIndex(name: "IX_Payments_PartyId", table: "Payments", column: "PartyId");
            migrationBuilder.CreateIndex(name: "IX_Payments_TransferGroupId", table: "Payments", column: "TransferGroupId");
            migrationBuilder.CreateIndex(name: "IX_Payments_IdempotencyKey", table: "Payments", column: "IdempotencyKey");

            migrationBuilder.CreateIndex(name: "IX_ReceiptVoucherLines_CheckId", table: "ReceiptVoucherLines", column: "CheckId");
            migrationBuilder.CreateIndex(name: "IX_ReceiptVoucherLines_PosTerminalId", table: "ReceiptVoucherLines", column: "PosTerminalId");
            migrationBuilder.CreateIndex(name: "IX_ReceiptVoucherLines_PosTransactionId", table: "ReceiptVoucherLines", column: "PosTransactionId");
            migrationBuilder.CreateIndex(name: "IX_ReceiptVoucherLines_ReceiptId", table: "ReceiptVoucherLines", column: "ReceiptId");
            migrationBuilder.CreateIndex(name: "IX_ReceiptVoucherLines_TreasuryAccountId", table: "ReceiptVoucherLines", column: "TreasuryAccountId");

            migrationBuilder.CreateIndex(name: "IX_PaymentVoucherLines_CheckId", table: "PaymentVoucherLines", column: "CheckId");
            migrationBuilder.CreateIndex(name: "IX_PaymentVoucherLines_PaymentId", table: "PaymentVoucherLines", column: "PaymentId");
            migrationBuilder.CreateIndex(name: "IX_PaymentVoucherLines_TreasuryAccountId", table: "PaymentVoucherLines", column: "TreasuryAccountId");

            migrationBuilder.CreateIndex(name: "IX_VoucherAllocations_PaymentId", table: "VoucherAllocations", column: "PaymentId");
            migrationBuilder.CreateIndex(name: "IX_VoucherAllocations_PurchaseInvoiceId", table: "VoucherAllocations", column: "PurchaseInvoiceId");
            migrationBuilder.CreateIndex(name: "IX_VoucherAllocations_PurchaseReturnId", table: "VoucherAllocations", column: "PurchaseReturnId");
            migrationBuilder.CreateIndex(name: "IX_VoucherAllocations_ReceiptId", table: "VoucherAllocations", column: "ReceiptId");
            migrationBuilder.CreateIndex(name: "IX_VoucherAllocations_SalesInvoiceId", table: "VoucherAllocations", column: "SalesInvoiceId");
            migrationBuilder.CreateIndex(name: "IX_VoucherAllocations_SalesReturnId", table: "VoucherAllocations", column: "SalesReturnId");

            // Note: SQLite ALTER TABLE cannot retroactively add FK constraints on existing Receipts/Payments tables;
            // all historical rows are preserved intact, and referential integrity is enforced in Application services.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "VoucherAllocations");
            migrationBuilder.DropTable(name: "PaymentVoucherLines");
            migrationBuilder.DropTable(name: "ReceiptVoucherLines");
            migrationBuilder.DropTable(name: "PaymentOperationTypes");

            migrationBuilder.DropIndex(name: "IX_Receipts_OperationTypeId", table: "Receipts");
            migrationBuilder.DropIndex(name: "IX_Receipts_PartyId", table: "Receipts");
            migrationBuilder.DropIndex(name: "IX_Receipts_TransferGroupId", table: "Receipts");
            migrationBuilder.DropIndex(name: "IX_Receipts_IdempotencyKey", table: "Receipts");

            migrationBuilder.DropIndex(name: "IX_Payments_OperationTypeId", table: "Payments");
            migrationBuilder.DropIndex(name: "IX_Payments_PartyId", table: "Payments");
            migrationBuilder.DropIndex(name: "IX_Payments_TransferGroupId", table: "Payments");
            migrationBuilder.DropIndex(name: "IX_Payments_IdempotencyKey", table: "Payments");

            migrationBuilder.DropColumn(name: "OperationTypeId", table: "Receipts");
            migrationBuilder.DropColumn(name: "PartyId", table: "Receipts");
            migrationBuilder.DropColumn(name: "CounterpartyTreasuryAccountId", table: "Receipts");
            migrationBuilder.DropColumn(name: "AccountingDocumentId", table: "Receipts");
            migrationBuilder.DropColumn(name: "TransferGroupId", table: "Receipts");
            migrationBuilder.DropColumn(name: "IdempotencyKey", table: "Receipts");
            migrationBuilder.DropColumn(name: "CreatedBy", table: "Receipts");
            migrationBuilder.DropColumn(name: "CreatedAt", table: "Receipts");
            migrationBuilder.DropColumn(name: "CancelledAt", table: "Receipts");
            migrationBuilder.DropColumn(name: "CancelReason", table: "Receipts");

            migrationBuilder.DropColumn(name: "OperationTypeId", table: "Payments");
            migrationBuilder.DropColumn(name: "PartyId", table: "Payments");
            migrationBuilder.DropColumn(name: "DiscountAmount", table: "Payments");
            migrationBuilder.DropColumn(name: "BankFeeAmount", table: "Payments");
            migrationBuilder.DropColumn(name: "CounterpartyTreasuryAccountId", table: "Payments");
            migrationBuilder.DropColumn(name: "AccountingDocumentId", table: "Payments");
            migrationBuilder.DropColumn(name: "TransferGroupId", table: "Payments");
            migrationBuilder.DropColumn(name: "IdempotencyKey", table: "Payments");
            migrationBuilder.DropColumn(name: "CreatedBy", table: "Payments");
            migrationBuilder.DropColumn(name: "CreatedAt", table: "Payments");
            migrationBuilder.DropColumn(name: "CancelledAt", table: "Payments");
            migrationBuilder.DropColumn(name: "CancelReason", table: "Payments");
        }
    }
}
