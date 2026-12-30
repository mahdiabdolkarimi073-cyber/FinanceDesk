using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnhanceFiscalYearsMultiYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Strictly additive SQLite-safe columns on FiscalYears (no AddForeignKeyOperation).
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedBy",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClosedBy",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CloseNote",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CarryForwardCompleted",
                table: "FiscalYears",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "CarryForwardAt",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CarryForwardBy",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CarryForwardDocumentId",
                table: "FiscalYears",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceFiscalYearId",
                table: "FiscalYears",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TemporaryAccountsClosed",
                table: "FiscalYears",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ClosingDocumentId",
                table: "FiscalYears",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReopenedAt",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReopenedBy",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReopenReason",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastActivityAt",
                table: "FiscalYears",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Description", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "CreatedAt", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "CreatedBy", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "ClosedAt", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "ClosedBy", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "CloseNote", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "CarryForwardCompleted", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "CarryForwardAt", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "CarryForwardBy", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "CarryForwardDocumentId", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "SourceFiscalYearId", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "TemporaryAccountsClosed", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "ClosingDocumentId", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "ReopenedAt", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "ReopenedBy", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "ReopenReason", table: "FiscalYears");
            migrationBuilder.DropColumn(name: "LastActivityAt", table: "FiscalYears");
        }
    }
}
