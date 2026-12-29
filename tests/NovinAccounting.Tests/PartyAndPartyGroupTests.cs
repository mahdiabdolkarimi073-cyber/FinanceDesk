using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class PartyAndPartyGroupTests : IDisposable
{
    private readonly string _dbPath;

    public PartyAndPartyGroupTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-parties-{Guid.NewGuid():N}.db");
        new DatabaseInitializationService(_dbPath).Initialize();
    }

    public void Dispose()
    {
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = _dbPath + suffix;
            if (File.Exists(p))
            {
                try { File.Delete(p); } catch { }
            }
        }
    }

    private (int FyId, TreasuryAccount Cash, Product Product, Supplier DefaultSupplier) SeedBasic()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال تست 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 10_000_000m);

        using var db = new NovinDbContext(_dbPath);
        var cash = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);

        var cs = new CustomerSupplierService(_dbPath);
        var sup = cs.AddSupplier(fy.Id, "SUP-0", "تأمین‌کننده پایه", "02155555555", "تهران");

        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(fy.Id, "PRD-1", "لپ‌تاپ تست", "90001", null, "عدد", salesPrice: 1_000_000m, minimumStock: 1m);

        new PurchaseService(_dbPath).Create(
            fy.Id, new DateTime(2026, 4, 1), sup.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 20m, 600_000m) }, 0m);

        return (fy.Id, cash, product, sup);
    }

    [Fact]
    public void Backfill_ExistingCustomerAndSupplierWithCollidingCodes_DoesNotMerge()
    {
        var (fyId, _, _, _) = SeedBasic();

        // Insert raw unlinked Customer and Supplier with colliding code "100".
        using (var db = new NovinDbContext(_dbPath))
        {
            var ar = db.Accounts.First(a => a.FiscalYearId == fyId && a.Code == "1210");
            var ap = db.Accounts.First(a => a.FiscalYearId == fyId && a.Code == "2111");
            db.Customers.Add(new Customer { Code = "100", Name = "مشتری تکراری", ReceivableAccountId = ar.Id, PartyId = null, IsActive = true });
            db.Suppliers.Add(new Supplier { Code = "100", Name = "تأمین‌کننده تکراری", PayableAccountId = ap.Id, PartyId = null, IsActive = true });
            db.SaveChanges();

            PartyService.EnsureExistingPartiesSynced(db);
            // Re-run to verify idempotency.
            PartyService.EnsureExistingPartiesSynced(db);

            var cust = db.Customers.First(c => c.Code == "100");
            var supp = db.Suppliers.First(s => s.Code == "100");
            Assert.NotNull(cust.PartyId);
            Assert.NotNull(supp.PartyId);
            Assert.NotEqual(cust.PartyId, supp.PartyId);

            var custParty = db.Parties.First(p => p.Id == cust.PartyId!.Value);
            var suppParty = db.Parties.First(p => p.Id == supp.PartyId!.Value);
            Assert.NotEqual(custParty.Code, suppParty.Code);
            Assert.True(custParty.IsCustomer);
            Assert.True(suppParty.IsSupplier);
        }
    }

    [Fact]
    public void PartyCrud_IndividualLegal_MultiRole_Phones_Banks_AndBalancedOpeningDocument()
    {
        var (fyId, _, _, _) = SeedBasic();
        var groupSvc = new PartyGroupService(_dbPath);
        var partySvc = new PartyService(_dbPath);

        var grp = groupSvc.SaveGroup(null, "VIP", "مشتریان ویژه", "گروه ویژه", true);

        // Create individual party with all 3 roles, multiple phones, multiple bank accounts, and debit opening balance.
        var saved = partySvc.SaveParty(fyId, new PartySaveInput
        {
            Code = "P-5001",
            Type = PartyType.Individual,
            FirstName = "علی",
            LastName = "رضایی",
            NationalId = "0012345678",
            EconomicCode = "1234567890",
            IsCustomer = true,
            IsSupplier = true,
            IsSeller = true,
            PartyGroupId = grp.Id,
            IsActive = true,
            OpeningBalance = 750_000m,
            OpeningBalanceNature = PartyBalanceNature.Debit,
            CreditLimit = 2_000_000m,
            CreditLimitBehavior = CreditLimitBehavior.Block,
            AllowCheckReceipt = true,
            Email = "ali@example.com",
            Gender = PartyGender.Male,
            BirthDate = new DateTime(1990, 5, 10),
            Province = "تهران",
            City = "تهران",
            PostalCode = "1234567890",
            Address = "خیابان ولیعصر",
            Notes = "یادداشت تست",
            Phones = new List<PartyPhoneInput>
            {
                new(PartyPhoneType.Mobile, "09121112233", "همراه اصلی", true),
                new(PartyPhoneType.Landline, "02188889999", "دفتر", false),
            },
            BankAccounts = new List<PartyBankAccountInput>
            {
                new("ملت", "123456", "IR001234", "6104337700001111", "علی رضایی", true),
                new("ملی", "987654", "IR009876", "6037991100002222", "علی رضایی", false),
            },
        });

        Assert.Equal("علی رضایی", saved.DisplayName);
        Assert.NotNull(saved.OpeningDocumentId);

        var loaded = partySvc.GetById(saved.Id)!;
        Assert.Equal(2, loaded.Phones.Count);
        Assert.Equal(2, loaded.BankAccounts.Count);
        Assert.Equal(grp.Id, loaded.PartyGroupId);

        var bal1 = partySvc.GetPartyBalance(saved.Id);
        Assert.Equal(750_000m, bal1.NetBalance);
        Assert.Equal(750_000m, bal1.DebitBalance);

        // Verify opening document is balanced (1210 Dr / 3100 Cr).
        using (var db = new NovinDbContext(_dbPath))
        {
            var openDoc = db.Documents.Include(d => d.Lines).First(d => d.Id == saved.OpeningDocumentId!.Value);
            Assert.True(openDoc.IsBalanced);
            Assert.Equal(750_000m, openDoc.TotalDebit);
            Assert.Equal(750_000m, openDoc.TotalCredit);
        }

        // Edit opening balance to Credit 300,000 -> old doc reversed, new balanced doc posted!
        partySvc.SaveParty(fyId, new PartySaveInput
        {
            Id = saved.Id,
            Code = "P-5001",
            Type = PartyType.Legal,
            CompanyName = "شرکت تجارت نوین",
            IsCustomer = true,
            IsSupplier = true,
            IsSeller = true,
            PartyGroupId = grp.Id,
            IsActive = true,
            OpeningBalance = 300_000m,
            OpeningBalanceNature = PartyBalanceNature.Credit,
            CreditLimit = 2_000_000m,
            CreditLimitBehavior = CreditLimitBehavior.Block,
            AllowCheckReceipt = true,
        });

        var bal2 = partySvc.GetPartyBalance(saved.Id);
        Assert.Equal(-300_000m, bal2.NetBalance);
        Assert.Equal(300_000m, bal2.CreditBalance);

        using (var db = new NovinDbContext(_dbPath))
        {
            var oldDoc = db.Documents.First(d => d.Id == saved.OpeningDocumentId!.Value);
            Assert.Equal(DocumentStatus.Reversed, oldDoc.Status);
            Assert.Contains(db.Documents, d => d.ReversalOfDocumentId == oldDoc.Id);
        }
    }

    [Fact]
    public void PartyBalance_DeduplicatesLines_WhenPartyIdAndCustomerIdBothSet()
    {
        var (fyId, cash, product, _) = SeedBasic();
        var partySvc = new PartyService(_dbPath);
        var salesSvc = new SalesService(_dbPath);

        var p = partySvc.SaveParty(fyId, new PartySaveInput
        {
            Code = "P-DUP",
            Type = PartyType.Individual,
            FirstName = "مریم",
            LastName = "اکبری",
            IsCustomer = true,
            IsActive = true,
            OpeningBalance = 0m,
        });

        int customerId;
        using (var db = new NovinDbContext(_dbPath))
            customerId = db.Customers.First(c => c.PartyId == p.Id).Id;

        salesSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 10), customerId, cash.Id,
            new List<SalesInvoiceItemInput> { new(product.Id, 1m, 1_000_000m) },
            0m, 0m, 0m, 0m,
            new List<SalesSettlementInput> { new(SettlementMethod.Credit, 1_000_000m) });

        // Balance must be exactly 1,000,000 — NOT 2,000,000!
        var bal = partySvc.GetPartyBalance(p.Id);
        Assert.Equal(1_000_000m, bal.NetBalance);

        var listRow = partySvc.GetParties().Single(r => r.Party.Id == p.Id);
        Assert.Equal(1_000_000m, listRow.DebitBalance);
    }

    [Fact]
    public void CreditLimit_BlockVsWarn_And_AllowCheckReceipt_Enforced()
    {
        var (fyId, cash, product, _) = SeedBasic();
        var partySvc = new PartyService(_dbPath);
        var salesSvc = new SalesService(_dbPath);
        var checkSvc = new CheckService(_dbPath);

        // Block party with limit 500,000 and AllowCheckReceipt = false
        var blocked = partySvc.SaveParty(fyId, new PartySaveInput
        {
            Code = "P-BLK",
            Type = PartyType.Individual,
            LastName = "مشتری محدود",
            IsCustomer = true,
            IsActive = true,
            CreditLimit = 500_000m,
            CreditLimitBehavior = CreditLimitBehavior.Block,
            AllowCheckReceipt = false,
        });

        int blockedCustId;
        using (var db = new NovinDbContext(_dbPath))
            blockedCustId = db.Customers.First(c => c.PartyId == blocked.Id).Id;

        // Credit sale exceeding limit throws even when allowCreditLimitWarning = true
        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.CreateAdvanced(
                fyId, new DateTime(2026, 4, 12), blockedCustId, cash.Id,
                new List<SalesInvoiceItemInput> { new(product.Id, 1m, 1_000_000m) },
                0m, 0m, 0m, 0m,
                new List<SalesSettlementInput> { new(SettlementMethod.Credit, 1_000_000m) },
                allowCreditLimitWarning: true));

        // Check settlement blocked on sales invoice
        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.CreateAdvanced(
                fyId, new DateTime(2026, 4, 12), blockedCustId, cash.Id,
                new List<SalesInvoiceItemInput> { new(product.Id, 1m, 1_000_000m) },
                0m, 0m, 0m, 0m,
                new List<SalesSettlementInput>
                {
                    new(SettlementMethod.Check, 1_000_000m, CheckNumber: "CH-1", BankName: "ملی", CheckDueDate: new DateTime(2026, 5, 1)),
                }));

        // CheckService.CreateReceived also blocked
        Assert.Throws<InvalidOperationException>(() =>
            checkSvc.CreateReceived(
                fyId, new DateTime(2026, 4, 12), new DateTime(2026, 5, 12), "CH-2", "ملی", 500_000m, blockedCustId, "چک تست"));

        // Warn party with limit 500,000
        var warn = partySvc.SaveParty(fyId, new PartySaveInput
        {
            Code = "P-WRN",
            Type = PartyType.Individual,
            LastName = "مشتری هشداری",
            IsCustomer = true,
            IsActive = true,
            CreditLimit = 500_000m,
            CreditLimitBehavior = CreditLimitBehavior.Warn,
            AllowCheckReceipt = true,
        });

        int warnCustId;
        using (var db = new NovinDbContext(_dbPath))
            warnCustId = db.Customers.First(c => c.PartyId == warn.Id).Id;

        var status = partySvc.CheckCustomerCreditStatus(warnCustId, 1_000_000m);
        Assert.True(status.IsExceeded);
        Assert.Equal(CreditLimitBehavior.Warn, status.Behavior);

        // Fails if warning not acknowledged, succeeds when acknowledged
        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.CreateAdvanced(
                fyId, new DateTime(2026, 4, 12), warnCustId, cash.Id,
                new List<SalesInvoiceItemInput> { new(product.Id, 1m, 1_000_000m) },
                0m, 0m, 0m, 0m,
                new List<SalesSettlementInput> { new(SettlementMethod.Credit, 1_000_000m) },
                allowCreditLimitWarning: false));

        var inv = salesSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 12), warnCustId, cash.Id,
            new List<SalesInvoiceItemInput> { new(product.Id, 1m, 1_000_000m) },
            0m, 0m, 0m, 0m,
            new List<SalesSettlementInput> { new(SettlementMethod.Credit, 1_000_000m) },
            allowCreditLimitWarning: true);
        Assert.NotNull(inv);
    }

    [Fact]
    public void InactiveParty_BlockedInNewTransactions_DeleteGuardedWhenHasTurnover_HistoryUnchanged()
    {
        var (fyId, cash, product, _) = SeedBasic();
        var partySvc = new PartyService(_dbPath);
        var salesSvc = new SalesService(_dbPath);
        var proformaSvc = new SalesProformaService(_dbPath);

        var party = partySvc.SaveParty(fyId, new PartySaveInput
        {
            Code = "P-ACT",
            Type = PartyType.Individual,
            LastName = "مشتری فعال",
            IsCustomer = true,
            IsActive = true,
        });

        int custId;
        using (var db = new NovinDbContext(_dbPath))
            custId = db.Customers.First(c => c.PartyId == party.Id).Id;

        var inv = salesSvc.CreateAdvanced(
            fyId, new DateTime(2026, 4, 5), custId, cash.Id,
            new List<SalesInvoiceItemInput> { new(product.Id, 1m, 1_000_000m) },
            0m, 0m, 0m, 0m,
            new List<SalesSettlementInput> { new(SettlementMethod.Cash, 1_000_000m, cash.Id) });

        // Delete must be rejected because of turnover
        Assert.Throws<InvalidOperationException>(() => partySvc.DeleteParty(party.Id));

        // Deactivate instead -> new sales invoice and proforma blocked
        partySvc.SetActive(party.Id, false);

        Assert.Throws<InvalidOperationException>(() =>
            salesSvc.CreateAdvanced(
                fyId, new DateTime(2026, 4, 6), custId, cash.Id,
                new List<SalesInvoiceItemInput> { new(product.Id, 1m, 1_000_000m) },
                0m, 0m, 0m, 0m,
                new List<SalesSettlementInput> { new(SettlementMethod.Cash, 1_000_000m, cash.Id) }));

        Assert.Throws<InvalidOperationException>(() =>
            proformaSvc.Create(
                fyId, new DateTime(2026, 4, 6), new DateTime(2026, 4, 20), custId,
                new List<ProformaItemInput> { new(product.Id, 1m, 1_000_000m) },
                0m, 0m, 0m, 0m, null));

        // Historical invoice still intact!
        var hist = salesSvc.GetSummaryById(inv.Id);
        Assert.NotNull(hist);
        Assert.Equal(1_000_000m, hist!.Invoice.Total);

        // Zero-activity party CAN be deleted cleanly
        var emptyParty = partySvc.SaveParty(fyId, new PartySaveInput
        {
            Code = "P-DEL",
            Type = PartyType.Individual,
            LastName = "بدون گردش",
            IsSeller = true,
            IsActive = true,
        });
        partySvc.DeleteParty(emptyParty.Id);
        Assert.Null(partySvc.GetById(emptyParty.Id));
    }

    [Fact]
    public void PartyGroup_Crud_BulkMove_And_DeleteBlockedWhileHasMembers()
    {
        var (fyId, _, _, _) = SeedBasic();
        var groupSvc = new PartyGroupService(_dbPath);
        var partySvc = new PartyService(_dbPath);

        var g1 = groupSvc.SaveGroup(null, "G1", "عمده‌فروشان", "توضیح ۱", true);
        var g2 = groupSvc.SaveGroup(null, "G2", "خرده‌فروشان", "توضیح ۲", true);

        var p1 = partySvc.SaveParty(fyId, new PartySaveInput { Code = "P-G1", Type = PartyType.Individual, LastName = "عضو ۱", IsCustomer = true, PartyGroupId = g1.Id });
        var p2 = partySvc.SaveParty(fyId, new PartySaveInput { Code = "P-G2", Type = PartyType.Individual, LastName = "عضو ۲", IsCustomer = true, PartyGroupId = g1.Id });

        Assert.Equal(2, groupSvc.GetGroupMembers(g1.Id).Count);
        Assert.Throws<InvalidOperationException>(() => groupSvc.DeleteGroup(g1.Id));

        // Bulk move both to g2
        var moved = groupSvc.MovePartiesToGroup(new[] { p1.Id, p2.Id }, g2.Id);
        Assert.Equal(2, moved);
        Assert.Empty(groupSvc.GetGroupMembers(g1.Id));
        Assert.Equal(2, groupSvc.GetGroupMembers(g2.Id).Count);

        // Now g1 can be deleted safely
        groupSvc.DeleteGroup(g1.Id);
        Assert.DoesNotContain(groupSvc.GetGroups(), g => g.Id == g1.Id);
    }
}
