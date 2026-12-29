using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovinAccounting.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentLinePartyIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = OFF;", suppressTransaction: true);

            migrationBuilder.Sql("""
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
                SELECT "Id", "DocumentId", "AccountId", "Description", "Debit", "Credit", NULL, NULL FROM "DocumentLines";
                DROP TABLE "DocumentLines";
                ALTER TABLE "__ef_new_DocumentLines" RENAME TO "DocumentLines";
                CREATE INDEX "IX_DocumentLines_AccountId" ON "DocumentLines" ("AccountId");
                CREATE INDEX "IX_DocumentLines_CustomerId" ON "DocumentLines" ("CustomerId");
                CREATE INDEX "IX_DocumentLines_DocumentId" ON "DocumentLines" ("DocumentId");
                CREATE INDEX "IX_DocumentLines_SupplierId" ON "DocumentLines" ("SupplierId");
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = ON;", suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("PRAGMA foreign_keys = OFF;", suppressTransaction: true);

            migrationBuilder.Sql("""
                CREATE TABLE "__ef_new_DocumentLines" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_DocumentLines" PRIMARY KEY AUTOINCREMENT,
                    "DocumentId" INTEGER NOT NULL,
                    "AccountId" INTEGER NOT NULL,
                    "Description" TEXT NOT NULL,
                    "Debit" TEXT NOT NULL,
                    "Credit" TEXT NOT NULL,
                    CONSTRAINT "FK_DocumentLines_Accounts_AccountId" FOREIGN KEY ("AccountId") REFERENCES "Accounts" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_DocumentLines_Documents_DocumentId" FOREIGN KEY ("DocumentId") REFERENCES "Documents" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "__ef_new_DocumentLines" ("Id", "DocumentId", "AccountId", "Description", "Debit", "Credit")
                SELECT "Id", "DocumentId", "AccountId", "Description", "Debit", "Credit" FROM "DocumentLines";
                DROP TABLE "DocumentLines";
                ALTER TABLE "__ef_new_DocumentLines" RENAME TO "DocumentLines";
                CREATE INDEX "IX_DocumentLines_AccountId" ON "DocumentLines" ("AccountId");
                CREATE INDEX "IX_DocumentLines_DocumentId" ON "DocumentLines" ("DocumentId");
                """);

            migrationBuilder.Sql("PRAGMA foreign_keys = ON;", suppressTransaction: true);
        }
    }
}
