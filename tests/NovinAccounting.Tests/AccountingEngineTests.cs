using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using Xunit;

namespace NovinAccounting.Tests;

public class AccountingEngineTests
{
    private static List<AccountingEngine.JournalLine> BalancedLines() => new()
    {
        new(1, 500m, 0m, "debit"),
        new(2, 0m, 500m, "credit"),
    };

    [Fact]
    public void CreateDocument_BalancedDoc_Passes()
    {
        var engine = new AccountingEngine();
        var doc = engine.CreateDocument(1, new DateTime(2024, 1, 1), "test", 1, BalancedLines());
        Assert.True(doc.IsBalanced);
        Assert.Equal(500m, doc.TotalDebit);
        Assert.Equal(500m, doc.TotalCredit);
        Assert.Equal(DocumentStatus.Posted, doc.Status);
    }

    [Fact]
    public void CreateDocument_UnbalancedDoc_Throws()
    {
        var engine = new AccountingEngine();
        var lines = new List<AccountingEngine.JournalLine>
        {
            new(1, 500m, 0m, "debit"),
            new(2, 0m, 400m, "credit"),
        };
        Assert.Throws<AccountingEngine.UnbalancedDocumentException>(
            () => engine.CreateDocument(1, DateTime.Today, "test", 1, lines));
    }

    [Fact]
    public void CreateDocument_SingleLine_Throws()
    {
        var engine = new AccountingEngine();
        var lines = new List<AccountingEngine.JournalLine> { new(1, 500m, 0m, "only") };
        Assert.Throws<AccountingEngine.NotEnoughLinesException>(
            () => engine.CreateDocument(1, DateTime.Today, "test", 1, lines));
    }

    [Fact]
    public void CreateDocument_BothDebitAndCreditOnOneLine_Throws()
    {
        var engine = new AccountingEngine();
        var lines = new List<AccountingEngine.JournalLine>
        {
            new(1, 500m, 300m, "both"),
            new(2, 0m, 500m, "credit"),
        };
        Assert.Throws<AccountingEngine.ZeroAmountLineException>(
            () => engine.CreateDocument(1, DateTime.Today, "test", 1, lines));
    }

    [Fact]
    public void CreateReversal_FlipsDebitAndCredit()
    {
        var engine = new AccountingEngine();
        var original = engine.CreateDocument(1, DateTime.Today, "orig", 1, BalancedLines());
        original.Id = 42;
        var reversal = engine.CreateReversal(original, 2, DateTime.Today);

        Assert.True(reversal.IsBalanced);
        Assert.Equal(original.TotalDebit, reversal.TotalCredit);
        Assert.Equal(original.TotalCredit, reversal.TotalDebit);
        Assert.Equal(42, reversal.ReversalOfDocumentId);
    }

    [Fact]
    public void CreateReversal_OnDraftDoc_Throws()
    {
        var engine = new AccountingEngine();
        var doc = engine.CreateDocument(1, DateTime.Today, "d", 1, BalancedLines());
        doc.Status = DocumentStatus.Draft;
        Assert.Throws<InvalidOperationException>(() => engine.CreateReversal(doc, 2, DateTime.Today));
    }

    [Fact]
    public void NaturalBalance_ComputesDebitMinusCredit()
    {
        var account = new Account { Id = 7, Type = AccountType.Asset };
        var lines = new List<AccountingDocumentLine>
        {
            new() { AccountId = 7, Debit = 300m, Credit = 0m },
            new() { AccountId = 7, Debit = 0m, Credit = 100m },
            new() { AccountId = 8, Debit = 999m, Credit = 0m },
        };
        Assert.Equal(200m, AccountingEngine.NaturalBalance(account, lines));
    }

    [Fact]
    public void SignedBalance_UsesNatureOfAccount()
    {
        var asset = new Account { Id = 7, Type = AccountType.Asset };
        var liability = new Account { Id = 8, Type = AccountType.Liability };
        var lines = new List<AccountingDocumentLine>
        {
            new() { AccountId = 7, Debit = 100m, Credit = 30m },
            new() { AccountId = 8, Debit = 40m, Credit = 90m },
        };
        Assert.Equal(70m, AccountingEngine.SignedBalance(asset, lines));
        Assert.Equal(50m, AccountingEngine.SignedBalance(liability, lines));
    }

    [Fact]
    public void Round_UsesAwayFromZero()
    {
        Assert.Equal(101m, AccountingEngine.Round(100.5m));
        Assert.Equal(100m, AccountingEngine.Round(100.4m));
    }
}

public class PersianCalendarTests
{
    [Fact]
    public void ToJalali_KnownDate()
    {
        // 2024-03-20 = 1 Farvardin 1403 (Nowruz)
        var (y, m, d) = PersianCalendarHelper.ToJalali(new DateTime(2024, 3, 20));
        Assert.Equal(1403, y);
        Assert.Equal(1, m);
        Assert.Equal(1, d);
    }

    [Fact]
    public void ToGregorian_RoundTrip()
    {
        var g = PersianCalendarHelper.ToGregorian(1403, 5, 15);
        var (y, m, d) = PersianCalendarHelper.ToJalali(g);
        Assert.Equal((1403, 5, 15), (y, m, d));
    }

    [Fact]
    public void ToGregorian_InvalidDay_Throws()
    {
        // 1402 is a common (non-leap) year, so Esfand 30 is invalid.
        Assert.Throws<ArgumentOutOfRangeException>(() => PersianCalendarHelper.ToGregorian(1402, 12, 30));
    }

    [Fact]
    public void ToGregorian_LeapYearEsfand30_Works()
    {
        var g1399 = PersianCalendarHelper.ToGregorian(1399, 12, 30);
        Assert.Equal(new DateTime(2021, 3, 20), g1399.Date);

        // 1403 is also a leap year in the Solar Hijri calendar.
        var g1403 = PersianCalendarHelper.ToGregorian(1403, 12, 30);
        Assert.Equal(new DateTime(2025, 3, 20), g1403.Date);
    }

    [Fact]
    public void PersianDigits_Converts()
    {
        var s = PersianNumberHelper.ToPersianDigits("123");
        Assert.Equal("\u06F1\u06F2\u06F3", s);
    }
}

public class InventoryServiceTests
{
    [Fact]
    public void ApplyReceipt_WeightedAverage()
    {
        var product = new Product { Id = 1, AverageCost = 100m };
        InventoryService.StockLookup = _ => 10m;
        InventoryService.ApplyReceipt(product, 10m, 200m);
        Assert.Equal(150m, product.AverageCost);
    }

    [Fact]
    public void ApplyReceipt_FirstReceipt_SetsCost()
    {
        var product = new Product { Id = 1, AverageCost = 0m };
        InventoryService.StockLookup = _ => 0m;
        InventoryService.ApplyReceipt(product, 5m, 80m);
        Assert.Equal(80m, product.AverageCost);
    }

    [Fact]
    public void GetIssueCost_UsesAverageCost()
    {
        var product = new Product { Id = 1, AverageCost = 33m };
        Assert.Equal(99m, InventoryService.GetIssueCost(product, 3m));
    }

    [Fact]
    public void ApplyReceipt_ZeroQuantity_Throws()
    {
        var product = new Product();
        Assert.Throws<ArgumentOutOfRangeException>(() => InventoryService.ApplyReceipt(product, 0m, 10m));
    }
}
