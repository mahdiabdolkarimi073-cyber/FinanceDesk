using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPosTerminalsAndTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PosTerminalId",
                table: "SalesInvoiceSettlements",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PosTransactionId",
                table: "SalesInvoiceSettlements",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PosTerminalId",
                table: "Receipts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PosTransactionId",
                table: "Receipts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PosTerminalId",
                table: "BankTransactions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PosTransactionId",
                table: "BankTransactions",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PosTerminals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    PspType = table.Column<int>(type: "INTEGER", nullable: false),
                    Brand = table.Column<string>(type: "TEXT", nullable: true),
                    Model = table.Column<string>(type: "TEXT", nullable: true),
                    TerminalId = table.Column<string>(type: "TEXT", nullable: false),
                    MerchantId = table.Column<string>(type: "TEXT", nullable: true),
                    SerialNumber = table.Column<string>(type: "TEXT", nullable: true),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    ConnectionType = table.Column<int>(type: "INTEGER", nullable: false),
                    IpAddress = table.Column<string>(type: "TEXT", nullable: true),
                    Port = table.Column<int>(type: "INTEGER", nullable: true),
                    ComPort = table.Column<string>(type: "TEXT", nullable: true),
                    LocalServiceUrl = table.Column<string>(type: "TEXT", nullable: true),
                    SdkDllPath = table.Column<string>(type: "TEXT", nullable: true),
                    ProtectedCredentials = table.Column<string>(type: "TEXT", nullable: true),
                    TimeoutSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastConnectionStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    LastConnectionCheckAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastConnectionMessage = table.Column<string>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PosTerminals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PosTerminals_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PosTransactions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IdempotencyKey = table.Column<string>(type: "TEXT", nullable: false),
                    PosTerminalId = table.Column<int>(type: "INTEGER", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    PspType = table.Column<int>(type: "INTEGER", nullable: false),
                    TerminalIdSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    TerminalNameSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    TransactionType = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    Currency = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    TraceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    MaskedCardNumber = table.Column<string>(type: "TEXT", nullable: true),
                    ResponseCode = table.Column<string>(type: "TEXT", nullable: true),
                    ResponseMessage = table.Column<string>(type: "TEXT", nullable: true),
                    RawStatusNote = table.Column<string>(type: "TEXT", nullable: true),
                    OriginalPosTransactionId = table.Column<int>(type: "INTEGER", nullable: true),
                    SalesInvoiceId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReceiptId = table.Column<int>(type: "INTEGER", nullable: true),
                    BankTransactionId = table.Column<int>(type: "INTEGER", nullable: true),
                    AccountingDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    FiscalYearId = table.Column<int>(type: "INTEGER", nullable: false),
                    IsLinked = table.Column<bool>(type: "INTEGER", nullable: false),
                    RequiresRecovery = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PosTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PosTransactions_PosTerminals_PosTerminalId",
                        column: x => x.PosTerminalId,
                        principalTable: "PosTerminals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PosTransactions_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BankTransactions_PosTransactionId",
                table: "BankTransactions",
                column: "PosTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_Receipts_PosTransactionId",
                table: "Receipts",
                column: "PosTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceSettlements_PosTransactionId",
                table: "SalesInvoiceSettlements",
                column: "PosTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_PosTerminals_Name",
                table: "PosTerminals",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosTerminals_TerminalId",
                table: "PosTerminals",
                column: "TerminalId");

            migrationBuilder.CreateIndex(
                name: "IX_PosTerminals_TreasuryAccountId",
                table: "PosTerminals",
                column: "TreasuryAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PosTransactions_CreatedAt",
                table: "PosTransactions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PosTransactions_IdempotencyKey",
                table: "PosTransactions",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosTransactions_PosTerminalId",
                table: "PosTransactions",
                column: "PosTerminalId");

            migrationBuilder.CreateIndex(
                name: "IX_PosTransactions_ReferenceNumber",
                table: "PosTransactions",
                column: "ReferenceNumber");

            migrationBuilder.CreateIndex(
                name: "IX_PosTransactions_SalesInvoiceId",
                table: "PosTransactions",
                column: "SalesInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PosTransactions_Status",
                table: "PosTransactions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PosTransactions_TraceNumber",
                table: "PosTransactions",
                column: "TraceNumber");

            migrationBuilder.CreateIndex(
                name: "IX_PosTransactions_TreasuryAccountId",
                table: "PosTransactions",
                column: "TreasuryAccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PosTransactions");
            migrationBuilder.DropTable(name: "PosTerminals");

            migrationBuilder.DropIndex(name: "IX_BankTransactions_PosTransactionId", table: "BankTransactions");
            migrationBuilder.DropIndex(name: "IX_Receipts_PosTransactionId", table: "Receipts");
            migrationBuilder.DropIndex(name: "IX_SalesInvoiceSettlements_PosTransactionId", table: "SalesInvoiceSettlements");

            migrationBuilder.DropColumn(name: "PosTerminalId", table: "BankTransactions");
            migrationBuilder.DropColumn(name: "PosTransactionId", table: "BankTransactions");
            migrationBuilder.DropColumn(name: "PosTerminalId", table: "Receipts");
            migrationBuilder.DropColumn(name: "PosTransactionId", table: "Receipts");
            migrationBuilder.DropColumn(name: "PosTerminalId", table: "SalesInvoiceSettlements");
            migrationBuilder.DropColumn(name: "PosTransactionId", table: "SalesInvoiceSettlements");
        }
    }
}
