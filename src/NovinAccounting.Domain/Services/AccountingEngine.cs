using System.Globalization;
using NovinAccounting.Domain.Entities;

namespace NovinAccounting.Domain.Services;

public class AccountingEngine
{
    public readonly record struct JournalLine(
        int AccountId,
        decimal Debit,
        decimal Credit,
        string Description,
        int? CustomerId = null,
        int? SupplierId = null,
        int? PartyId = null);

    public sealed class UnbalancedDocumentException : Exception
    {
        public UnbalancedDocumentException(decimal totalDebit, decimal totalCredit)
            : base($"Document is not balanced: Debit {totalDebit}, Credit {totalCredit}") { }
    }

    public sealed class NotEnoughLinesException : Exception
    {
        public NotEnoughLinesException() : base("A document must have at least two lines.") { }
    }

    public sealed class ZeroAmountLineException : Exception
    {
        public ZeroAmountLineException() : base("Every line must have a non-zero debit or credit amount, not both.") { }
    }

    public AccountingDocument CreateDocument(
        int documentNumber, DateTime date, string description, int fiscalYearId,
        IReadOnlyList<JournalLine> lines, bool isAutomatic = false,
        string? referenceType = null, int? referenceId = null, int? reversalOfDocumentId = null)
    {
        if (lines.Count < 2)
            throw new NotEnoughLinesException();

        foreach (var line in lines)
        {
            if ((line.Debit != 0m && line.Credit != 0m) || (line.Debit == 0m && line.Credit == 0m))
                throw new ZeroAmountLineException();
            if (line.Debit < 0m || line.Credit < 0m)
                throw new ZeroAmountLineException();
        }

        var doc = new AccountingDocument
        {
            DocumentNumber = documentNumber,
            Date = date,
            Description = description,
            Status = DocumentStatus.Posted,
            IsAutomatic = isAutomatic,
            ReferenceType = referenceType,
            ReferenceId = referenceId,
            ReversalOfDocumentId = reversalOfDocumentId,
            FiscalYearId = fiscalYearId,
        };

        foreach (var line in lines)
        {
            doc.Lines.Add(new AccountingDocumentLine
            {
                AccountId = line.AccountId,
                Debit = line.Debit,
                Credit = line.Credit,
                Description = line.Description,
                CustomerId = line.CustomerId,
                SupplierId = line.SupplierId,
                PartyId = line.PartyId,
            });
        }

        if (!doc.IsBalanced)
            throw new UnbalancedDocumentException(doc.TotalDebit, doc.TotalCredit);

        return doc;
    }

    public AccountingDocument CreateReversal(AccountingDocument original, int documentNumber, DateTime date)
    {
        if (original.Status != DocumentStatus.Posted)
            throw new InvalidOperationException("Only posted documents can be reversed.");

        var lines = original.Lines
            .Select(l => new JournalLine(l.AccountId, l.Credit, l.Debit, $"برگشت - {l.Description}", l.CustomerId, l.SupplierId, l.PartyId))
            .ToList();

        var reversal = CreateDocument(
            documentNumber, date, $"برگشت - {original.Description}", original.FiscalYearId,
            lines, isAutomatic: true, referenceType: original.ReferenceType,
            referenceId: original.ReferenceId, reversalOfDocumentId: original.Id);

        reversal.ReversalOfDocument = original;
        return reversal;
    }

    public static decimal SignedBalance(Account account, IEnumerable<AccountingDocumentLine> lines)
    {
        decimal debit = account.OpeningDebit;
        decimal credit = account.OpeningCredit;
        foreach (var l in lines.Where(l => l.AccountId == account.Id))
        {
            debit += l.Debit;
            credit += l.Credit;
        }
        return account.Type switch
        {
            AccountType.Asset or AccountType.Expense => debit - credit,
            _ => credit - debit,
        };
    }

    public static decimal NaturalBalance(Account account, IEnumerable<AccountingDocumentLine> lines)
    {
        decimal debit = account.OpeningDebit;
        decimal credit = account.OpeningCredit;
        foreach (var l in lines.Where(l => l.AccountId == account.Id))
        {
            debit += l.Debit;
            credit += l.Credit;
        }
        return debit - credit;
    }

    public static bool IsDebitNature(Account account) =>
        account.Type is AccountType.Asset or AccountType.Expense;

    public static decimal Round(decimal amount) =>
        Math.Round(amount, 0, MidpointRounding.AwayFromZero);
}

public class InventoryService
{
    /// <summary>
    /// Weighted average cost method. On each purchase receipt the product's average cost is recomputed.
    /// </summary>
    public static void ApplyReceipt(Product product, decimal quantity, decimal unitCost, decimal currentStock)
    {
        if (quantity <= 0m) throw new ArgumentOutOfRangeException(nameof(quantity));
        if (unitCost < 0m) throw new ArgumentOutOfRangeException(nameof(unitCost));

        var currentTotalCost = currentStock * product.AverageCost;
        var newQty = currentStock + quantity;
        var newTotalCost = currentTotalCost + quantity * unitCost;

        product.AverageCost = newQty == 0m
            ? unitCost
            : AccountingEngine.Round(newTotalCost / newQty);
    }

    public static void ApplyReceipt(Product product, decimal quantity, decimal unitCost)
        => ApplyReceipt(product, quantity, unitCost, StockLookup(product.Id));

    // Set by the data layer after loading movements; keeps the domain free of persistence concerns.
    public static Func<int, decimal> StockLookup { get; set; } = _ => 0m;

    public static decimal GetStock(int productId) => StockLookup(productId);

    public static decimal GetIssueCost(Product product, decimal quantity)
    {
        if (quantity <= 0m) throw new ArgumentOutOfRangeException(nameof(quantity));
        return AccountingEngine.Round(product.AverageCost * quantity);
    }

    public static decimal GetInventoryValue(IEnumerable<Product> products) =>
        products.Sum(p => GetStock(p.Id) * p.AverageCost);
}

public static class PersianCalendarHelper
{
    private static readonly PersianCalendar Pc = new();

    public static (int Year, int Month, int Day) ToJalali(DateTime gregorian) =>
        (Pc.GetYear(gregorian), Pc.GetMonth(gregorian), Pc.GetDayOfMonth(gregorian));

    public static DateTime ToGregorian(int jYear, int jMonth, int jDay)
    {
        if (jMonth < 1 || jMonth > 12) throw new ArgumentOutOfRangeException(nameof(jMonth));
        if (jDay < 1 || jDay > 31) throw new ArgumentOutOfRangeException(nameof(jDay));
        if (jMonth <= 6 && jDay > 31) throw new ArgumentOutOfRangeException(nameof(jDay));
        if (jMonth is >= 7 and <= 11 && jDay > 30) throw new ArgumentOutOfRangeException(nameof(jDay));
        var lastMonthDays = Pc.IsLeapYear(jYear) ? 30 : 29;
        if (jMonth == 12 && jDay > lastMonthDays)
            throw new ArgumentOutOfRangeException(nameof(jDay));
        return Pc.ToDateTime(jYear, jMonth, jDay, 0, 0, 0, 0);
    }

    public static DateTime StartOfJalaliYear(int jYear) => Pc.ToDateTime(jYear, 1, 1, 0, 0, 0, 0);

    public static DateTime EndOfJalaliYear(int jYear)
    {
        var lastMonthDays = Pc.IsLeapYear(jYear) ? 30 : 29;
        return Pc.ToDateTime(jYear, 12, lastMonthDays, 23, 59, 59, 0);
    }
}

public static class PersianNumberHelper
{
    public static string ToPersianDigits(string input) =>
        input.Replace("0", "\u06F0").Replace("1", "\u06F1").Replace("2", "\u06F2")
             .Replace("3", "\u06F3").Replace("4", "\u06F4").Replace("5", "\u06F5")
             .Replace("6", "\u06F6").Replace("7", "\u06F7").Replace("8", "\u06F8")
             .Replace("9", "\u06F9");

    public static string FormatMoney(decimal amount) =>
        amount.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"));

    public static string FormatMoneyRial(decimal amount) =>
        FormatMoney(amount) + " " + "\u0631\u06CC\u0627\u0644";
}
