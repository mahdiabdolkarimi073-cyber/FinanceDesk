using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Infrastructure;
using Xunit;

namespace NovinAccounting.Tests;

public class PosModuleTests : IDisposable
{
    private readonly string _dbPath;
    private readonly string _keyPath;

    public PosModuleTests()
    {
        var id = Guid.NewGuid().ToString("N");
        _dbPath = Path.Combine(Path.GetTempPath(), $"novin-pos-{id}.db");
        _keyPath = Path.Combine(Path.GetTempPath(), $"novin-pos-{id}.poskey");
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
        if (File.Exists(_keyPath))
        {
            try { File.Delete(_keyPath); } catch { }
        }
    }

    private sealed class StubHttpHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;
        public int CallCount { get; private set; }
        public string? LastPath { get; private set; }
        public string? LastBody { get; private set; }

        public StubHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastPath = request.RequestUri?.AbsolutePath;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return await _handler(request, cancellationToken);
        }
    }

    private static HttpResponseMessage JsonResponse(object payload, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
        };

    private (int FyId, TreasuryAccount Cash, TreasuryAccount BankAcc1, TreasuryAccount BankAcc2, Customer Customer, Supplier Supplier, Product Product) SeedBasic()
    {
        var fy = new FiscalYearService(_dbPath).Create(
            "سال تست کارتخوان 1405", new DateTime(2026, 3, 21), new DateTime(2027, 3, 20), true, openingCashBalance: 20_000_000m);

        var bankSvc = new BankService(_dbPath);
        var banks = bankSvc.GetBanks(includeInactive: true);
        var melli = banks.First(b => b.Code == "017");
        var mellat = banks.First(b => b.Code == "012");

        var acc1 = bankSvc.CreateBankAccount(
            fy.Id, melli.Id, "جاری ملی مرکزی", "0102030405",
            "IR060170000000100324200001", "6037991234567890",
            "شعبه مرکزی", "شرکت نوین", "حساب متصل به POS اول",
            isDefaultReceipt: true, isDefaultPayment: false,
            openingBalance: 5_000_000m, openingDate: new DateTime(2026, 3, 21));

        var acc2 = bankSvc.CreateBankAccount(
            fy.Id, mellat.Id, "جاری ملت شعبه دوم", "0908070605",
            "IR120120000000200324200002", "6104331234567890",
            "شعبه بازار", "شرکت نوین", "حساب متصل به POS دوم",
            isDefaultReceipt: false, isDefaultPayment: true,
            openingBalance: 2_000_000m, openingDate: new DateTime(2026, 3, 21));

        var cs = new CustomerSupplierService(_dbPath);
        var customer = cs.AddCustomer(fy.Id, "C-POS-1", "مشتری تست کارتخوان", "09120002222", "تهران", 5_000_000m);
        var supplier = cs.AddSupplier(fy.Id, "S-POS-1", "تأمین‌کننده تست کارتخوان", "02144445555", "تهران");

        var invSvc = new InventoryItemService(_dbPath);
        var product = invSvc.AddProduct(fy.Id, "P-POS-1", "کالای تست کارتخوان", "900001", null, "عدد", salesPrice: 500_000m, minimumStock: 1m);

        TreasuryAccount cash;
        using (var db = new NovinDbContext(_dbPath))
        {
            PartyService.EnsureExistingPartiesSynced(db);
            cash = db.TreasuryAccounts.First(t => t.Type == TreasuryAccountType.Cash);
        }

        new PurchaseService(_dbPath).Create(
            fy.Id, new DateTime(2026, 3, 22), supplier.Id, InvoiceType.Cash, cash.Id,
            new List<(int, decimal, decimal)> { (product.Id, 20m, 300_000m) }, shipping: 0m);

        return (fy.Id, cash, acc1, acc2, customer, supplier, product);
    }

    private PosTerminal AddBridgeTerminal(int bankAccountId, string name = "کارتخوان صندوق ۱", string terminalId = "12345678", bool isDefault = true)
    {
        return new PosTerminalService(_dbPath, _keyPath).Save(new PosTerminalUpsertRequest(
            Id: null,
            Name: name,
            PspType: PosPspType.GenericLocalHttpBridge,
            Brand: "PAX",
            Model: "S910",
            TerminalId: terminalId,
            MerchantId: "000123456789",
            SerialNumber: "SN-9001",
            TreasuryAccountId: bankAccountId,
            ConnectionType: PosConnectionType.LocalService,
            IpAddress: null,
            Port: null,
            ComPort: null,
            LocalServiceUrl: "http://127.0.0.1:8090",
            SdkDllPath: null,
            PlainSecretCredential: null,
            ClearCredential: false,
            TimeoutSeconds: 30,
            IsActive: true,
            IsDefault: isDefault,
            Notes: "تست واسط محلی"));
    }

    [Fact]
    public void TerminalCrud_ValidatesBankAccount_EnforcesSingleDefault_AndSafelyDisablesWithHistory()
    {
        var (fyId, cash, acc1, acc2, _, _, _) = SeedBasic();
        var termSvc = new PosTerminalService(_dbPath, _keyPath);

        // Cash treasury account must be rejected
        Assert.Throws<InvalidOperationException>(() => termSvc.Save(new PosTerminalUpsertRequest(
            null, "نامعتبر روی صندوق", PosPspType.GenericLocalHttpBridge, null, null, "1111", null, null,
            cash.Id, PosConnectionType.LocalService, null, null, null, "http://127.0.0.1:8090", null,
            null, false, 30, true, true, null)));

        // Inactive bank account must be rejected
        new BankService(_dbPath).ToggleBankAccountActive(acc2.Id, false);
        Assert.Throws<InvalidOperationException>(() => termSvc.Save(new PosTerminalUpsertRequest(
            null, "نامعتبر روی بانک غیرفعال", PosPspType.GenericLocalHttpBridge, null, null, "2222", null, null,
            acc2.Id, PosConnectionType.LocalService, null, null, null, "http://127.0.0.1:8090", null,
            null, false, 30, true, false, null)));
        new BankService(_dbPath).ToggleBankAccountActive(acc2.Id, true);

        // First active terminal automatically becomes default
        var t1 = AddBridgeTerminal(acc1.Id, "کارتخوان ۱", "1001", isDefault: false);
        Assert.True(t1.IsDefault);

        // Setting t2 as default clears t1.IsDefault
        var t2 = AddBridgeTerminal(acc2.Id, "کارتخوان ۲", "1002", isDefault: true);
        Assert.True(t2.IsDefault);
        Assert.False(termSvc.GetById(t1.Id)!.IsDefault);

        // Duplicate name rejected
        Assert.Throws<InvalidOperationException>(() => AddBridgeTerminal(acc1.Id, "کارتخوان ۱", "1003", isDefault: false));

        // Unused terminal is deleted cleanly
        var deleted = termSvc.DeleteOrDisable(t1.Id, out var delMsg);
        Assert.True(deleted);
        Assert.Contains("حذف", delMsg);
        Assert.Null(termSvc.GetById(t1.Id));

        // Terminal with transaction history is disabled instead of deleted
        using (var db = new NovinDbContext(_dbPath))
        {
            db.PosTransactions.Add(new PosTransaction
            {
                IdempotencyKey = Guid.NewGuid().ToString("N"),
                PosTerminalId = t2.Id,
                TreasuryAccountId = acc2.Id,
                PspType = t2.PspType,
                TerminalIdSnapshot = t2.TerminalId,
                TerminalNameSnapshot = t2.Name,
                TransactionType = PosTransactionType.Purchase,
                Amount = 100_000m,
                Currency = "IRR",
                Status = PosTransactionStatus.Failed,
                FiscalYearId = fyId,
                CreatedBy = "tester",
                CreatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        var wasDeleted = termSvc.DeleteOrDisable(t2.Id, out var disableMsg);
        Assert.False(wasDeleted);
        Assert.Contains("غیرفعال", disableMsg);
        var t2Reloaded = termSvc.GetById(t2.Id);
        Assert.NotNull(t2Reloaded);
        Assert.False(t2Reloaded!.IsActive);
        Assert.False(t2Reloaded.IsDefault);
    }

    [Fact]
    public void CardMasker_AndCredentialProtector_NeverExposeSensitiveData()
    {
        // Full 16-digit PAN is always masked
        Assert.Equal("603799******1234", PosCardMasker.Mask("6037991234561234"));
        // Persian digits and dashes normalized & masked
        Assert.Equal("610433******7890", PosCardMasker.Mask("۶۱۰۴-۳۳۱۲-۳۴۵۶-۷۸۹۰"));
        // Already masked PAN preserved safely
        Assert.Equal("603799******1234", PosCardMasker.Mask("603799******1234"));
        Assert.Null(PosCardMasker.Mask(""));
        Assert.Null(PosCardMasker.Mask(null));
        Assert.Equal("****", PosCardMasker.Mask("12345"));

        // AES-256-GCM encryption round-trip with runtime-generated .poskey
        const string secret = "merchant-secret-token-987654";
        var protectedVal = PosCredentialProtector.Protect(secret, _keyPath);
        Assert.NotNull(protectedVal);
        Assert.StartsWith("enc:v1:", protectedVal);
        Assert.DoesNotContain(secret, protectedVal);
        Assert.Equal(secret, PosCredentialProtector.Unprotect(protectedVal, _keyPath));
        Assert.Equal("••••••••", PosCredentialProtector.MaskForDisplay(protectedVal));
        Assert.Equal("", PosCredentialProtector.MaskForDisplay(null));
        Assert.True(File.Exists(_keyPath));
    }

    [Fact]
    public async Task IranianPspAdapter_WithoutLocalBridge_HonestlyReturnsSdkRequired()
    {
        var (_, _, acc1, _, _, _, _) = SeedBasic();
        var term = new PosTerminalService(_dbPath, _keyPath).Save(new PosTerminalUpsertRequest(
            null, "سامان مستقیم", PosPspType.SamanSep, "Pax", "S90", "98765432", "00112233", "SN-1",
            acc1.Id, PosConnectionType.Lan, "192.168.1.50", 1197, null, null, null,
            null, false, 30, true, true, null));

        var provider = PosProviderRegistry.Resolve(PosPspType.SamanSep);
        var resp = await provider.SendPurchaseAsync(term, new PosPaymentRequest(Guid.NewGuid().ToString("N"), 250_000m, "IRR"));

        Assert.Equal(PosTransactionStatus.Failed, resp.Status);
        Assert.Equal("SDK_REQUIRED", resp.ResponseCode);
        Assert.Contains("نیازمند SDK یا مستندات PSP", resp.ResponseMessage);
    }

    [Fact]
    public async Task LocalBridge_Purchase_StrictIdempotency_TimeoutUnknown_Inquiry_AndRecovery_WorkEndToEnd()
    {
        var (fyId, _, acc1, _, customer, _, _) = SeedBasic();
        var terminal = AddBridgeTerminal(acc1.Id);
        var txnSvc = new PosTransactionService(_dbPath);

        // 1. Successful purchase masks PAN and flags RequiresRecovery until linked
        var successHandler = new StubHttpHandler((_, _) => Task.FromResult(JsonResponse(new
        {
            success = true,
            responseCode = "00",
            message = "تراکنش با موفقیت انجام شد",
            traceNumber = "123456",
            referenceNumber = "998877665544",
            cardNumber = "6037991122334455",
        })));

        var idemKey = Guid.NewGuid().ToString("N");
        var txn = await txnSvc.ExecutePurchaseAsync(
            fyId, terminal.Id, 450_000m, idemKey, "admin", invoiceHint: "101", bridgeHandler: successHandler);

        Assert.Equal(PosTransactionStatus.Succeeded, txn.Status);
        Assert.Equal("603799******4455", txn.MaskedCardNumber);
        Assert.Equal("123456", txn.TraceNumber);
        Assert.Equal("998877665544", txn.ReferenceNumber);
        Assert.False(txn.IsLinked);
        Assert.True(txn.RequiresRecovery);
        Assert.Equal(1, successHandler.CallCount);
        Assert.Contains(txnSvc.GetUnlinkedSucceededTransactions(fyId), x => x.Id == txn.Id);

        // 2. Strict idempotency: repeating with same key returns existing record WITHOUT second HTTP call
        var txnRepeat = await txnSvc.ExecutePurchaseAsync(
            fyId, terminal.Id, 450_000m, idemKey, "admin", bridgeHandler: successHandler);
        Assert.Equal(txn.Id, txnRepeat.Id);
        Assert.Equal(1, successHandler.CallCount);

        // 3. Recovery links unlinked succeeded POS txn to strictly 1 Receipt, 1 balanced AccountingDocument, 1 BankTransaction
        var recovered = txnSvc.ReconcileUnlinkedToReceipt(txn.Id, new DateTime(2026, 4, 1), null, customer.Id, "بازیابی دریافت تست", "admin");
        Assert.True(recovered.IsLinked);
        Assert.False(recovered.RequiresRecovery);
        Assert.NotNull(recovered.ReceiptId);
        Assert.NotNull(recovered.AccountingDocumentId);
        Assert.NotNull(recovered.BankTransactionId);
        Assert.DoesNotContain(txnSvc.GetUnlinkedSucceededTransactions(fyId), x => x.Id == txn.Id);

        // Double reconciliation must be rejected
        Assert.Throws<InvalidOperationException>(() =>
            txnSvc.ReconcileUnlinkedToReceipt(txn.Id, new DateTime(2026, 4, 1), null, customer.Id, "تکراری", "admin"));

        using (var db = new NovinDbContext(_dbPath))
        {
            Assert.Equal(1, db.Receipts.Count(r => r.PosTransactionId == txn.Id));
            Assert.Equal(1, db.BankTransactions.Count(b => b.PosTransactionId == txn.Id));
            var doc = db.Documents.Include(d => d.Lines).First(d => d.Id == recovered.AccountingDocumentId);
            Assert.Equal(doc.Lines.Sum(l => l.Debit), doc.Lines.Sum(l => l.Credit));
            Assert.Equal(450_000m, doc.Lines.Sum(l => l.Debit));
        }

        // 4. Timeout / network failure maps to Unknown (NOT Failed), and Inquiry resolves it to Succeeded
        var timeoutHandler = new StubHttpHandler((_, _) => throw new HttpRequestException("Connection reset"));
        var unknownKey = Guid.NewGuid().ToString("N");
        var unknownTxn = await txnSvc.ExecutePurchaseAsync(
            fyId, terminal.Id, 200_000m, unknownKey, "admin", bridgeHandler: timeoutHandler);

        Assert.Equal(PosTransactionStatus.Unknown, unknownTxn.Status);
        Assert.Contains(txnSvc.GetUnknownTransactions(fyId), x => x.Id == unknownTxn.Id);

        // Retry with same idempotency key must be blocked while Unknown
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            txnSvc.ExecutePurchaseAsync(fyId, terminal.Id, 200_000m, unknownKey, "admin", bridgeHandler: successHandler));

        var inquiryHandler = new StubHttpHandler((_, _) => Task.FromResult(JsonResponse(new
        {
            status = "succeeded",
            responseCode = "00",
            message = "استعلام موفق",
            traceNumber = "654321",
            referenceNumber = "112233445566",
            maskedPan = "621986******0001",
        })));
        var resolved = await txnSvc.InquireAsync(unknownTxn.Id, bridgeHandler: inquiryHandler);
        Assert.Equal(PosTransactionStatus.Succeeded, resolved.Status);
        Assert.True(resolved.RequiresRecovery);
        Assert.Equal("654321", resolved.TraceNumber);
        Assert.Equal("/inquiry", inquiryHandler.LastPath);

        // 5. Health fallback message has no stray characters
        var healthHandler = new StubHttpHandler((req, _) =>
            req.RequestUri!.AbsolutePath == "/ping"
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound))
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var testRes = await new PosTerminalService(_dbPath, _keyPath).TestConnectionAsync(terminal.Id, bridgeHandler: healthHandler);
        Assert.Equal(PosConnectionStatus.Connected, testRes.Status);
        Assert.DoesNotContain("hv", testRes.Message);
    }

    [Fact]
    public async Task MixedSalesInvoice_WithPosSettlement_PostsSingleBalancedDoc_AndPopulatesReports()
    {
        var (fyId, cash, acc1, _, customer, _, product) = SeedBasic();
        var terminal = AddBridgeTerminal(acc1.Id, "کارتخوان فروش", "55667788");
        var txnSvc = new PosTransactionService(_dbPath);

        // Total invoice: 2 * 500,000 = 1,000,000 -> Cash 400,000 + POS 600,000
        var handler = new StubHttpHandler((_, _) => Task.FromResult(JsonResponse(new
        {
            success = true,
            responseCode = "00",
            traceNumber = "777001",
            referenceNumber = "888000999111",
            cardNumber = "5892101234567890",
        })));

        var posTxn = await txnSvc.ExecutePurchaseAsync(
            fyId, terminal.Id, 600_000m, Guid.NewGuid().ToString("N"), "cashier", bridgeHandler: handler);

        var invoice = new SalesService(_dbPath).CreateAdvanced(
            fyId, new DateTime(2026, 4, 2), customer.Id, cash.Id,
            new List<SalesInvoiceItemInput> { new(product.Id, 2m, 500_000m) },
            invoiceDiscountPercent: 0m, invoiceDiscountAmount: 0m, taxRate: 0m, shipping: 0m,
            settlements: new List<SalesSettlementInput>
            {
                new(SettlementMethod.Cash, 400_000m, cash.Id),
                new(SettlementMethod.Pos, 600_000m, acc1.Id,
                    ReferenceNumber: posTxn.ReferenceNumber,
                    PosTerminalId: terminal.Id,
                    PosTransactionId: posTxn.Id),
            });

        using (var db = new NovinDbContext(_dbPath))
        {
            var docs = db.Documents.Include(d => d.Lines)
                .Where(d => d.ReferenceType == "SalesInvoice" && d.ReferenceId == invoice.Id)
                .ToList();
            Assert.Single(docs);
            Assert.Equal(docs[0].Lines.Sum(l => l.Debit), docs[0].Lines.Sum(l => l.Credit));

            var settlement = db.SalesInvoiceSettlements.First(s => s.SalesInvoiceId == invoice.Id && s.Method == SettlementMethod.Pos);
            Assert.Equal(terminal.Id, settlement.PosTerminalId);
            Assert.Equal(posTxn.Id, settlement.PosTransactionId);

            var receipt = db.Receipts.First(r => r.SalesInvoiceId == invoice.Id && r.Type == ReceiptPaymentType.Pos);
            Assert.Equal(posTxn.Id, receipt.PosTransactionId);
            Assert.Equal(600_000m, receipt.Amount);

            var bt = db.BankTransactions.Single(b => b.PosTransactionId == posTxn.Id);
            Assert.Equal(docs[0].Id, bt.AccountingDocumentId);
            Assert.Equal(receipt.Id, bt.ReceiptId);
            Assert.Equal(600_000m, bt.Amount);

            var posReloaded = db.PosTransactions.First(p => p.Id == posTxn.Id);
            Assert.True(posReloaded.IsLinked);
            Assert.False(posReloaded.RequiresRecovery);
            Assert.Equal(invoice.Id, posReloaded.SalesInvoiceId);
            Assert.Equal("589210******7890", posReloaded.MaskedCardNumber);
        }

        // Reports
        var reports = new PosReportService(_dbPath);
        var byTerminal = reports.GetTerminalTurnoverReport(fyId);
        Assert.Single(byTerminal);
        Assert.Equal(600_000m, byTerminal[0].SucceededTotal);
        Assert.Equal(1, byTerminal[0].SucceededCount);

        Assert.Single(reports.GetByPspReport(fyId));
        Assert.Single(reports.GetByBankAccountReport(fyId));
        Assert.NotEmpty(reports.GetDailySummaryReport(fyId));
        Assert.NotEmpty(reports.GetMonthlySummaryReport(fyId));
    }
}
