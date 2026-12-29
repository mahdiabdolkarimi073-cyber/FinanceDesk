using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDashtNineModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Additive columns on existing tables
            migrationBuilder.AddColumn<bool>(
                name: "IsCentralCashBox",
                table: "TreasuryAccounts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AccountOffsetId",
                table: "VoucherAllocations",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "ExpenseCategories",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "ExpenseCategories",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PartyId",
                table: "Expenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceNumber",
                table: "Expenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Expenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AccountingDocumentId",
                table: "Expenses",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCancelled",
                table: "Expenses",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "Expenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "Expenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedBy",
                table: "Expenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Expenses",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CheckKind",
                table: "Checks",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "BranchName",
                table: "Checks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccountNumber",
                table: "Checks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SayadId",
                table: "Checks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccountHolderName",
                table: "Checks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PartyId",
                table: "Checks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsOpeningCheck",
                table: "Checks",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CreatedBy",
                table: "Checks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Checks",
                type: "TEXT",
                nullable: true);

            // Module 1: ExpensePaymentLines
            migrationBuilder.CreateTable(
                name: "ExpensePaymentLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ExpenseId = table.Column<int>(type: "INTEGER", nullable: false),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    BankName = table.Column<string>(type: "TEXT", nullable: true),
                    BranchName = table.Column<string>(type: "TEXT", nullable: true),
                    DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpensePaymentLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpensePaymentLines_Expenses_ExpenseId",
                        column: x => x.ExpenseId,
                        principalTable: "Expenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExpensePaymentLines_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ExpensePaymentLines_Checks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "Checks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            // Module 3: AccountOffsets & AccountOffsetLines
            migrationBuilder.CreateTable(
                name: "AccountOffsets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OffsetNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Date = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FirstPartyId = table.Column<int>(type: "INTEGER", nullable: false),
                    SecondPartyId = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    AccountingDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsCancelled = table.Column<bool>(type: "INTEGER", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelReason = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FiscalYearId = table.Column<int>(type: "INTEGER", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountOffsets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountOffsets_Parties_FirstPartyId",
                        column: x => x.FirstPartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountOffsets_Parties_SecondPartyId",
                        column: x => x.SecondPartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AccountOffsetLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AccountOffsetId = table.Column<int>(type: "INTEGER", nullable: false),
                    PartyId = table.Column<int>(type: "INTEGER", nullable: false),
                    Direction = table.Column<int>(type: "INTEGER", nullable: false),
                    TargetType = table.Column<string>(type: "TEXT", nullable: true),
                    TargetId = table.Column<int>(type: "INTEGER", nullable: true),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountOffsetLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountOffsetLines_AccountOffsets_AccountOffsetId",
                        column: x => x.AccountOffsetId,
                        principalTable: "AccountOffsets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AccountOffsetLines_Parties_PartyId",
                        column: x => x.PartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Module 4 & 5: CashierProfiles & CashierCloseRecords
            migrationBuilder.CreateTable(
                name: "CashierProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                    PartyId = table.Column<int>(type: "INTEGER", nullable: true),
                    Username = table.Column<string>(type: "TEXT", nullable: true),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashierProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashierProfiles_Parties_PartyId",
                        column: x => x.PartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_CashierProfiles_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CashierCloseRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CloseNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    CashierProfileId = table.Column<int>(type: "INTEGER", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    PeriodFrom = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PeriodTo = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CloseDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpectedCash = table.Column<decimal>(type: "TEXT", nullable: false),
                    CountedCash = table.Column<decimal>(type: "TEXT", nullable: false),
                    DifferenceAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    HandoverAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    CentralCashAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    DifferenceReason = table.Column<string>(type: "TEXT", nullable: true),
                    DifferenceDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    HandoverTransferGroupId = table.Column<string>(type: "TEXT", nullable: true),
                    IsCancelled = table.Column<bool>(type: "INTEGER", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelReason = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FiscalYearId = table.Column<int>(type: "INTEGER", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashierCloseRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CashierCloseRecords_CashierProfiles_CashierProfileId",
                        column: x => x.CashierProfileId,
                        principalTable: "CashierProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashierCloseRecords_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CashierCloseRecords_TreasuryAccounts_CentralCashAccountId",
                        column: x => x.CentralCashAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            // Module 8 & 9: AssetGroups, FixedAssets, FixedAssetPaymentLines, FixedAssetDisposals
            migrationBuilder.CreateTable(
                name: "AssetGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    LedgerAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    AccumulatedDepreciationAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssetGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssetGroups_Accounts_LedgerAccountId",
                        column: x => x.LedgerAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AssetGroups_Accounts_AccumulatedDepreciationAccountId",
                        column: x => x.AccumulatedDepreciationAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "FixedAssets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AssetNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    AssetGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    AcquisitionDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    RemainingQuantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    UnitCost = table.Column<decimal>(type: "TEXT", nullable: false),
                    InitialValue = table.Column<decimal>(type: "TEXT", nullable: false),
                    AccumulatedDepreciation = table.Column<decimal>(type: "TEXT", nullable: false),
                    Specifications = table.Column<string>(type: "TEXT", nullable: true),
                    VendorPartyId = table.Column<int>(type: "INTEGER", nullable: true),
                    SettlementType = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    AccountingDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsCancelled = table.Column<bool>(type: "INTEGER", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelReason = table.Column<string>(type: "TEXT", nullable: true),
                    FiscalYearId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FixedAssets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FixedAssets_AssetGroups_AssetGroupId",
                        column: x => x.AssetGroupId,
                        principalTable: "AssetGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FixedAssets_Parties_VendorPartyId",
                        column: x => x.VendorPartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "FixedAssetPaymentLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FixedAssetId = table.Column<int>(type: "INTEGER", nullable: false),
                    Method = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "TEXT", nullable: false),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    CheckId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FixedAssetPaymentLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FixedAssetPaymentLines_FixedAssets_FixedAssetId",
                        column: x => x.FixedAssetId,
                        principalTable: "FixedAssets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FixedAssetPaymentLines_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_FixedAssetPaymentLines_Checks_CheckId",
                        column: x => x.CheckId,
                        principalTable: "Checks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "FixedAssetDisposals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DisposalNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    FixedAssetId = table.Column<int>(type: "INTEGER", nullable: false),
                    DisposalDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Quantity = table.Column<decimal>(type: "TEXT", nullable: false),
                    Reason = table.Column<int>(type: "INTEGER", nullable: false),
                    BookValue = table.Column<decimal>(type: "TEXT", nullable: false),
                    SaleAmount = table.Column<decimal>(type: "TEXT", nullable: false),
                    GainOrLoss = table.Column<decimal>(type: "TEXT", nullable: false),
                    BuyerPartyId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReceiptMethod = table.Column<int>(type: "INTEGER", nullable: true),
                    TreasuryAccountId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReferenceNumber = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    AccountingDocumentId = table.Column<int>(type: "INTEGER", nullable: true),
                    ReceiptId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsCancelled = table.Column<bool>(type: "INTEGER", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelReason = table.Column<string>(type: "TEXT", nullable: true),
                    FiscalYearId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FixedAssetDisposals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FixedAssetDisposals_FixedAssets_FixedAssetId",
                        column: x => x.FixedAssetId,
                        principalTable: "FixedAssets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FixedAssetDisposals_Parties_BuyerPartyId",
                        column: x => x.BuyerPartyId,
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_FixedAssetDisposals_TreasuryAccounts_TreasuryAccountId",
                        column: x => x.TreasuryAccountId,
                        principalTable: "TreasuryAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            // Indexes
            migrationBuilder.CreateIndex(name: "IX_Expenses_PartyId", table: "Expenses", column: "PartyId");
            migrationBuilder.CreateIndex(name: "IX_ExpensePaymentLines_ExpenseId", table: "ExpensePaymentLines", column: "ExpenseId");
            migrationBuilder.CreateIndex(name: "IX_ExpensePaymentLines_CheckId", table: "ExpensePaymentLines", column: "CheckId");
            migrationBuilder.CreateIndex(name: "IX_ExpensePaymentLines_TreasuryAccountId", table: "ExpensePaymentLines", column: "TreasuryAccountId");

            migrationBuilder.CreateIndex(name: "IX_Checks_PartyId", table: "Checks", column: "PartyId");
            migrationBuilder.CreateIndex(name: "IX_Checks_SayadId", table: "Checks", column: "SayadId");
            migrationBuilder.CreateIndex(name: "IX_Checks_IsOpeningCheck", table: "Checks", column: "IsOpeningCheck");

            migrationBuilder.CreateIndex(name: "IX_VoucherAllocations_AccountOffsetId", table: "VoucherAllocations", column: "AccountOffsetId");

            migrationBuilder.CreateIndex(name: "IX_AccountOffsets_OffsetNumber", table: "AccountOffsets", column: "OffsetNumber", unique: true);
            migrationBuilder.CreateIndex(name: "IX_AccountOffsets_FirstPartyId", table: "AccountOffsets", column: "FirstPartyId");
            migrationBuilder.CreateIndex(name: "IX_AccountOffsets_SecondPartyId", table: "AccountOffsets", column: "SecondPartyId");
            migrationBuilder.CreateIndex(name: "IX_AccountOffsetLines_AccountOffsetId", table: "AccountOffsetLines", column: "AccountOffsetId");
            migrationBuilder.CreateIndex(name: "IX_AccountOffsetLines_PartyId", table: "AccountOffsetLines", column: "PartyId");
            migrationBuilder.CreateIndex(name: "IX_AccountOffsetLines_TargetType_TargetId", table: "AccountOffsetLines", columns: new[] { "TargetType", "TargetId" });

            migrationBuilder.CreateIndex(name: "IX_CashierProfiles_Code", table: "CashierProfiles", column: "Code", unique: true);
            migrationBuilder.CreateIndex(name: "IX_CashierProfiles_TreasuryAccountId", table: "CashierProfiles", column: "TreasuryAccountId", unique: true);
            migrationBuilder.CreateIndex(name: "IX_CashierProfiles_PartyId", table: "CashierProfiles", column: "PartyId");

            migrationBuilder.CreateIndex(name: "IX_CashierCloseRecords_CloseNumber", table: "CashierCloseRecords", column: "CloseNumber", unique: true);
            migrationBuilder.CreateIndex(name: "IX_CashierCloseRecords_CashierProfileId_PeriodFrom_PeriodTo", table: "CashierCloseRecords", columns: new[] { "CashierProfileId", "PeriodFrom", "PeriodTo" });
            migrationBuilder.CreateIndex(name: "IX_CashierCloseRecords_TreasuryAccountId", table: "CashierCloseRecords", column: "TreasuryAccountId");
            migrationBuilder.CreateIndex(name: "IX_CashierCloseRecords_CentralCashAccountId", table: "CashierCloseRecords", column: "CentralCashAccountId");

            migrationBuilder.CreateIndex(name: "IX_AssetGroups_Code", table: "AssetGroups", column: "Code", unique: true);
            migrationBuilder.CreateIndex(name: "IX_AssetGroups_LedgerAccountId", table: "AssetGroups", column: "LedgerAccountId");
            migrationBuilder.CreateIndex(name: "IX_AssetGroups_AccumulatedDepreciationAccountId", table: "AssetGroups", column: "AccumulatedDepreciationAccountId");

            migrationBuilder.CreateIndex(name: "IX_FixedAssets_AssetNumber", table: "FixedAssets", column: "AssetNumber", unique: true);
            migrationBuilder.CreateIndex(name: "IX_FixedAssets_Code", table: "FixedAssets", column: "Code", unique: true);
            migrationBuilder.CreateIndex(name: "IX_FixedAssets_AssetGroupId", table: "FixedAssets", column: "AssetGroupId");
            migrationBuilder.CreateIndex(name: "IX_FixedAssets_VendorPartyId", table: "FixedAssets", column: "VendorPartyId");

            migrationBuilder.CreateIndex(name: "IX_FixedAssetPaymentLines_FixedAssetId", table: "FixedAssetPaymentLines", column: "FixedAssetId");
            migrationBuilder.CreateIndex(name: "IX_FixedAssetPaymentLines_TreasuryAccountId", table: "FixedAssetPaymentLines", column: "TreasuryAccountId");
            migrationBuilder.CreateIndex(name: "IX_FixedAssetPaymentLines_CheckId", table: "FixedAssetPaymentLines", column: "CheckId");

            migrationBuilder.CreateIndex(name: "IX_FixedAssetDisposals_DisposalNumber", table: "FixedAssetDisposals", column: "DisposalNumber", unique: true);
            migrationBuilder.CreateIndex(name: "IX_FixedAssetDisposals_FixedAssetId", table: "FixedAssetDisposals", column: "FixedAssetId");
            migrationBuilder.CreateIndex(name: "IX_FixedAssetDisposals_BuyerPartyId", table: "FixedAssetDisposals", column: "BuyerPartyId");
            migrationBuilder.CreateIndex(name: "IX_FixedAssetDisposals_TreasuryAccountId", table: "FixedAssetDisposals", column: "TreasuryAccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FixedAssetDisposals");
            migrationBuilder.DropTable(name: "FixedAssetPaymentLines");
            migrationBuilder.DropTable(name: "FixedAssets");
            migrationBuilder.DropTable(name: "AssetGroups");
            migrationBuilder.DropTable(name: "CashierCloseRecords");
            migrationBuilder.DropTable(name: "CashierProfiles");
            migrationBuilder.DropTable(name: "AccountOffsetLines");
            migrationBuilder.DropTable(name: "AccountOffsets");
            migrationBuilder.DropTable(name: "ExpensePaymentLines");

            migrationBuilder.DropIndex(name: "IX_Expenses_PartyId", table: "Expenses");
            migrationBuilder.DropIndex(name: "IX_Checks_PartyId", table: "Checks");
            migrationBuilder.DropIndex(name: "IX_Checks_SayadId", table: "Checks");
            migrationBuilder.DropIndex(name: "IX_Checks_IsOpeningCheck", table: "Checks");
            migrationBuilder.DropIndex(name: "IX_VoucherAllocations_AccountOffsetId", table: "VoucherAllocations");

            migrationBuilder.DropColumn(name: "IsCentralCashBox", table: "TreasuryAccounts");
            migrationBuilder.DropColumn(name: "AccountOffsetId", table: "VoucherAllocations");
            migrationBuilder.DropColumn(name: "IsActive", table: "ExpenseCategories");
            migrationBuilder.DropColumn(name: "Description", table: "ExpenseCategories");
            migrationBuilder.DropColumn(name: "PartyId", table: "Expenses");
            migrationBuilder.DropColumn(name: "ReferenceNumber", table: "Expenses");
            migrationBuilder.DropColumn(name: "Notes", table: "Expenses");
            migrationBuilder.DropColumn(name: "AccountingDocumentId", table: "Expenses");
            migrationBuilder.DropColumn(name: "IsCancelled", table: "Expenses");
            migrationBuilder.DropColumn(name: "CancelledAt", table: "Expenses");
            migrationBuilder.DropColumn(name: "CancelReason", table: "Expenses");
            migrationBuilder.DropColumn(name: "CreatedBy", table: "Expenses");
            migrationBuilder.DropColumn(name: "CreatedAt", table: "Expenses");
            migrationBuilder.DropColumn(name: "CheckKind", table: "Checks");
            migrationBuilder.DropColumn(name: "BranchName", table: "Checks");
            migrationBuilder.DropColumn(name: "AccountNumber", table: "Checks");
            migrationBuilder.DropColumn(name: "SayadId", table: "Checks");
            migrationBuilder.DropColumn(name: "AccountHolderName", table: "Checks");
            migrationBuilder.DropColumn(name: "PartyId", table: "Checks");
            migrationBuilder.DropColumn(name: "IsOpeningCheck", table: "Checks");
            migrationBuilder.DropColumn(name: "CreatedBy", table: "Checks");
            migrationBuilder.DropColumn(name: "CreatedAt", table: "Checks");
        }
    }
}
