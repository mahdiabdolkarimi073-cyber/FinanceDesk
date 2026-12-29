using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public static class PaymentOperationCodes
{
    // 7 default payment / transfer operation types (Dasht aligned)
    public const string PaySupplier = "PAY_SUPPLIER";
    public const string PayCustomer = "PAY_CUSTOMER";
    public const string PayOther = "PAY_OTHER";
    public const string TransferCashToBank = "TRF_CASH_TO_BANK";
    public const string TransferBankToCash = "TRF_BANK_TO_CASH";
    public const string TransferBankToBank = "TRF_BANK_TO_BANK";
    public const string TransferCashierCharge = "TRF_CASHIER_CHARGE";

    // 4 default receipt operation types (Dasht aligned)
    public const string ReceiveCustomer = "REC_CUSTOMER";
    public const string ReceiveSupplier = "REC_SUPPLIER";
    public const string ReceiveOther = "REC_OTHER";
    public const string ReceiveCashCharge = "REC_CASH_CHARGE";

    public static bool IsTransferCode(string? code) =>
        code is TransferCashToBank or TransferBankToCash or TransferBankToBank or TransferCashierCharge;
}

public static class VoucherLabels
{
    public static string Category(PaymentOperationCategory c) => c switch
    {
        PaymentOperationCategory.Payment => "پرداخت",
        PaymentOperationCategory.Receipt => "دریافت",
        PaymentOperationCategory.Transfer => "انتقال",
        _ => "نامشخص",
    };

    public static string Nature(PaymentAccountingNature n) => n switch
    {
        PaymentAccountingNature.Asset => "دارایی",
        PaymentAccountingNature.Expense => "هزینه",
        PaymentAccountingNature.Liability => "بدهی",
        PaymentAccountingNature.Income => "درآمد",
        PaymentAccountingNature.Transfer => "انتقال بین حساب‌ها",
        _ => "نامشخص",
    };

    public static string Method(VoucherMethodKind m) => m switch
    {
        VoucherMethodKind.Cash => "نقد",
        VoucherMethodKind.Check => "چک",
        VoucherMethodKind.Pos => "کارتخوان (POS)",
        VoucherMethodKind.DepositSlip => "فیش واریزی / حواله بانکی",
        VoucherMethodKind.BankTransfer => "انتقال بانکی / حواله",
        VoucherMethodKind.PartyCredit => "اعتبار طرف حساب",
        VoucherMethodKind.Discount => "تخفیف دریافتی",
        VoucherMethodKind.Other => "سایر",
        _ => "سایر",
    };

    public static string LegacyType(ReceiptPaymentType t) => t switch
    {
        ReceiptPaymentType.Cash => "نقد",
        ReceiptPaymentType.BankTransfer => "حواله / انتقال بانکی",
        ReceiptPaymentType.Check => "چک",
        ReceiptPaymentType.Pos => "کارتخوان (POS)",
        _ => "سایر",
    };

    public static string Status(bool isCancelled) => isCancelled ? "ابطال‌شده" : "تأییدشده";

    public static ReceiptPaymentType ToLegacyType(IEnumerable<VoucherMethodKind> methods)
    {
        var list = methods.Where(m => m != VoucherMethodKind.Discount).ToList();
        if (list.Count == 0) return ReceiptPaymentType.Cash;
        var primary = list[0];
        return primary switch
        {
            VoucherMethodKind.Cash => ReceiptPaymentType.Cash,
            VoucherMethodKind.Check => ReceiptPaymentType.Check,
            VoucherMethodKind.Pos => ReceiptPaymentType.Pos,
            VoucherMethodKind.DepositSlip or VoucherMethodKind.BankTransfer => ReceiptPaymentType.BankTransfer,
            _ => ReceiptPaymentType.Cash,
        };
    }

    public static string FormatJalali(DateTime date)
    {
        var (y, m, d) = PersianCalendarHelper.ToJalali(date);
        return PersianNumberHelper.ToPersianDigits($"{y:0000}/{m:00}/{d:00}");
    }

    public static string TargetTypeLabel(string type) => type switch
    {
        "SalesInvoice" => "فاکتور فروش",
        "PurchaseInvoice" => "فاکتور خرید",
        "SalesReturn" => "برگشت از فروش",
        "PurchaseReturn" => "برگشت از خرید",
        _ => "سند",
    };
}

internal static class TreasuryBalanceHelper
{
    public static decimal GetAccountBalance(NovinDbContext db, int fiscalYearId, int treasuryAccountId)
    {
        var acc = db.TreasuryAccounts.Include(t => t.LedgerAccount).FirstOrDefault(t => t.Id == treasuryAccountId)
            ?? throw new InvalidOperationException("حساب صندوق/بانک یافت نشد.");
        var opening = acc.LedgerAccount.OpeningDebit - acc.LedgerAccount.OpeningCredit;
        var lines = db.DocumentLines
            .Where(l => l.AccountId == acc.LedgerAccountId
                        && l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed))
            .Select(l => new { l.Debit, l.Credit })
            .ToList();
        return opening + lines.Sum(l => l.Debit - l.Credit);
    }

    public static (int? PartyId, int? CustomerId, int? SupplierId, string Name, int DefaultLedgerId)
        ResolveParty(NovinDbContext db, int fiscalYearId, int? partyId, int? customerId, int? supplierId, bool preferReceivable)
    {
        Party? party = null;
        Customer? customer = null;
        Supplier? supplier = null;

        if (partyId.HasValue)
        {
            party = db.Parties.FirstOrDefault(p => p.Id == partyId.Value)
                ?? throw new InvalidOperationException("طرف حساب انتخاب‌شده یافت نشد.");
            if (!party.IsActive)
                throw new InvalidOperationException($"طرف حساب «{party.DisplayName}» غیرفعال است.");
            customer = db.Customers.FirstOrDefault(c => c.PartyId == party.Id);
            supplier = db.Suppliers.FirstOrDefault(s => s.PartyId == party.Id);
        }
        else if (customerId.HasValue)
        {
            customer = db.Customers.FirstOrDefault(c => c.Id == customerId.Value)
                ?? throw new InvalidOperationException("مشتری انتخاب‌شده یافت نشد.");
            if (!customer.IsActive)
                throw new InvalidOperationException($"مشتری «{customer.Name}» غیرفعال است.");
            if (customer.PartyId.HasValue)
                party = db.Parties.FirstOrDefault(p => p.Id == customer.PartyId.Value);
            if (party is not null && !party.IsActive)
                throw new InvalidOperationException($"طرف حساب «{party.DisplayName}» غیرفعال است.");
        }
        else if (supplierId.HasValue)
        {
            supplier = db.Suppliers.FirstOrDefault(s => s.Id == supplierId.Value)
                ?? throw new InvalidOperationException("تأمین‌کننده انتخاب‌شده یافت نشد.");
            if (!supplier.IsActive)
                throw new InvalidOperationException($"تأمین‌کننده «{supplier.Name}» غیرفعال است.");
            if (supplier.PartyId.HasValue)
                party = db.Parties.FirstOrDefault(p => p.Id == supplier.PartyId.Value);
            if (party is not null && !party.IsActive)
                throw new InvalidOperationException($"طرف حساب «{party.DisplayName}» غیرفعال است.");
        }
        else
        {
            return (null, null, null, "", 0);
        }

        int ledgerId;
        if (preferReceivable)
        {
            if (customer is not null)
                ledgerId = db.Accounts.FirstOrDefault(a => a.Id == customer.ReceivableAccountId && a.FiscalYearId == fiscalYearId)?.Id
                    ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210").Id;
            else if (supplier is not null)
                ledgerId = db.Accounts.FirstOrDefault(a => a.Id == supplier.PayableAccountId && a.FiscalYearId == fiscalYearId)?.Id
                    ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111").Id;
            else
                ledgerId = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210").Id;
        }
        else
        {
            if (supplier is not null)
                ledgerId = db.Accounts.FirstOrDefault(a => a.Id == supplier.PayableAccountId && a.FiscalYearId == fiscalYearId)?.Id
                    ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111").Id;
            else if (customer is not null)
                ledgerId = db.Accounts.FirstOrDefault(a => a.Id == customer.ReceivableAccountId && a.FiscalYearId == fiscalYearId)?.Id
                    ?? db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210").Id;
            else
                ledgerId = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111").Id;
        }

        var name = party?.DisplayName ?? customer?.Name ?? supplier?.Name ?? "طرف حساب";
        return (party?.Id, customer?.Id, supplier?.Id, name, ledgerId);
    }

    public static decimal GetSalesInvoiceSettled(NovinDbContext db, int salesInvoiceId, int? excludeReceiptId = null, int? excludeOffsetId = null)
    {
        var invSettled = db.SalesInvoiceSettlements.Where(s => s.SalesInvoiceId == salesInvoiceId).Sum(s => (decimal?)s.Amount) ?? 0m;
        var directReceipts = db.Receipts
            .Where(r => r.SalesInvoiceId == salesInvoiceId && !r.IsCancelled && (!excludeReceiptId.HasValue || r.Id != excludeReceiptId.Value))
            .Sum(r => (decimal?)r.Amount) ?? 0m;
        var allocs = db.VoucherAllocations
            .Include(a => a.Receipt)
            .Include(a => a.Payment)
            .Where(a => a.SalesInvoiceId == salesInvoiceId
                        && a.AccountOffsetId == null
                        && ((a.ReceiptId != null && !a.Receipt!.IsCancelled && (!excludeReceiptId.HasValue || a.ReceiptId != excludeReceiptId.Value))
                            || (a.PaymentId != null && !a.Payment!.IsCancelled)))
            .Sum(a => (decimal?)a.AllocatedAmount) ?? 0m;
        var offsets = db.AccountOffsetLines
            .Include(l => l.AccountOffset)
            .Where(l => l.TargetType == "SalesInvoice" && l.TargetId == salesInvoiceId
                        && !l.AccountOffset!.IsCancelled
                        && (!excludeOffsetId.HasValue || l.AccountOffsetId != excludeOffsetId.Value))
            .Sum(l => (decimal?)l.Amount) ?? 0m;
        // Avoid double-counting legacy SalesInvoiceSettlement receipts that also set Receipt.SalesInvoiceId
        return Math.Max(invSettled, directReceipts) + allocs + offsets;
    }

    public static decimal GetPurchaseInvoiceSettled(NovinDbContext db, int purchaseInvoiceId, int? excludePaymentId = null, int? excludeOffsetId = null)
    {
        var invSettled = db.PurchaseInvoiceSettlements.Where(s => s.PurchaseInvoiceId == purchaseInvoiceId).Sum(s => (decimal?)s.Amount) ?? 0m;
        var directPayments = db.Payments
            .Where(p => p.PurchaseInvoiceId == purchaseInvoiceId && !p.IsCancelled && (!excludePaymentId.HasValue || p.Id != excludePaymentId.Value))
            .Sum(p => (decimal?)p.Amount) ?? 0m;
        var allocs = db.VoucherAllocations
            .Include(a => a.Payment)
            .Include(a => a.Receipt)
            .Where(a => a.PurchaseInvoiceId == purchaseInvoiceId
                        && a.AccountOffsetId == null
                        && ((a.PaymentId != null && !a.Payment!.IsCancelled && (!excludePaymentId.HasValue || a.PaymentId != excludePaymentId.Value))
                            || (a.ReceiptId != null && !a.Receipt!.IsCancelled)))
            .Sum(a => (decimal?)a.AllocatedAmount) ?? 0m;
        var offsets = db.AccountOffsetLines
            .Include(l => l.AccountOffset)
            .Where(l => l.TargetType == "PurchaseInvoice" && l.TargetId == purchaseInvoiceId
                        && !l.AccountOffset!.IsCancelled
                        && (!excludeOffsetId.HasValue || l.AccountOffsetId != excludeOffsetId.Value))
            .Sum(l => (decimal?)l.Amount) ?? 0m;
        return Math.Max(invSettled, directPayments) + allocs + offsets;
    }

    public static decimal GetSalesReturnSettled(NovinDbContext db, int salesReturnId, int? excludePaymentId = null, int? excludeOffsetId = null)
    {
        var retSettled = db.SalesReturnSettlements.Where(s => s.SalesReturnId == salesReturnId).Sum(s => (decimal?)s.Amount) ?? 0m;
        var directPayments = db.Payments
            .Where(p => p.SalesReturnId == salesReturnId && !p.IsCancelled && (!excludePaymentId.HasValue || p.Id != excludePaymentId.Value))
            .Sum(p => (decimal?)p.Amount) ?? 0m;
        var allocs = db.VoucherAllocations
            .Include(a => a.Payment)
            .Include(a => a.Receipt)
            .Where(a => a.SalesReturnId == salesReturnId
                        && a.AccountOffsetId == null
                        && ((a.PaymentId != null && !a.Payment!.IsCancelled && (!excludePaymentId.HasValue || a.PaymentId != excludePaymentId.Value))
                            || (a.ReceiptId != null && !a.Receipt!.IsCancelled)))
            .Sum(a => (decimal?)a.AllocatedAmount) ?? 0m;
        var offsets = db.AccountOffsetLines
            .Include(l => l.AccountOffset)
            .Where(l => l.TargetType == "SalesReturn" && l.TargetId == salesReturnId
                        && !l.AccountOffset!.IsCancelled
                        && (!excludeOffsetId.HasValue || l.AccountOffsetId != excludeOffsetId.Value))
            .Sum(l => (decimal?)l.Amount) ?? 0m;
        return Math.Max(retSettled, directPayments) + allocs + offsets;
    }

    public static decimal GetPurchaseReturnSettled(NovinDbContext db, int purchaseReturnId, int? excludeReceiptId = null, int? excludeOffsetId = null)
    {
        var retSettled = db.PurchaseReturnSettlements.Where(s => s.PurchaseReturnId == purchaseReturnId).Sum(s => (decimal?)s.Amount) ?? 0m;
        var directReceipts = db.Receipts
            .Where(r => r.PurchaseReturnId == purchaseReturnId && !r.IsCancelled && (!excludeReceiptId.HasValue || r.Id != excludeReceiptId.Value))
            .Sum(r => (decimal?)r.Amount) ?? 0m;
        var allocs = db.VoucherAllocations
            .Include(a => a.Receipt)
            .Include(a => a.Payment)
            .Where(a => a.PurchaseReturnId == purchaseReturnId
                        && a.AccountOffsetId == null
                        && ((a.ReceiptId != null && !a.Receipt!.IsCancelled && (!excludeReceiptId.HasValue || a.ReceiptId != excludeReceiptId.Value))
                            || (a.PaymentId != null && !a.Payment!.IsCancelled)))
            .Sum(a => (decimal?)a.AllocatedAmount) ?? 0m;
        var offsets = db.AccountOffsetLines
            .Include(l => l.AccountOffset)
            .Where(l => l.TargetType == "PurchaseReturn" && l.TargetId == purchaseReturnId
                        && !l.AccountOffset!.IsCancelled
                        && (!excludeOffsetId.HasValue || l.AccountOffsetId != excludeOffsetId.Value))
            .Sum(l => (decimal?)l.Amount) ?? 0m;
        return Math.Max(retSettled, directReceipts) + allocs + offsets;
    }
}

public sealed record PaymentOperationTypeUpsertRequest(
    int? Id,
    string? Code,
    string Title,
    PaymentOperationCategory Category,
    PaymentAccountingNature Nature,
    bool IsExpense,
    bool IsAsset,
    int? LedgerAccountId,
    int? DetailPartyId,
    bool IsActive,
    int SortOrder,
    string? Description);

public sealed record PaymentOperationTypeRow(
    PaymentOperationType Entity,
    string CategoryLabel,
    string NatureLabel,
    string LedgerAccountLabel,
    string DetailPartyLabel,
    int UsageCount);

public class PaymentOperationTypeService
{
    private readonly string _dbPath;
    public PaymentOperationTypeService(string dbPath) => _dbPath = dbPath;

    public static void EnsureDefaultTypes(NovinDbContext db)
    {
        var defaults = new (string Code, string Title, PaymentOperationCategory Cat, PaymentAccountingNature Nat, bool IsExp, bool IsAsset, int Sort, string Desc)[]
        {
            // 7 default payment / transfer types (Dasht Season 1 Ep 5)
            (PaymentOperationCodes.PaySupplier, "پرداخت به تأمین‌کننده", PaymentOperationCategory.Payment, PaymentAccountingNature.Liability, false, false, 1, "تسویه بدهی یا پیش‌پرداخت به تأمین‌کننده"),
            (PaymentOperationCodes.PayCustomer, "پرداخت به مشتری", PaymentOperationCategory.Payment, PaymentAccountingNature.Asset, false, false, 2, "استرداد وجه یا پرداخت بابت برگشت از فروش به مشتری"),
            (PaymentOperationCodes.PayOther, "پرداخت سایر", PaymentOperationCategory.Payment, PaymentAccountingNature.Expense, true, false, 3, "پرداخت‌های متفرقه، هزینه‌ها و سایر مصارف"),
            (PaymentOperationCodes.TransferCashToBank, "انتقال صندوق به بانک", PaymentOperationCategory.Transfer, PaymentAccountingNature.Transfer, false, true, 4, "واریز وجه نقد از صندوق به حساب بانکی"),
            (PaymentOperationCodes.TransferBankToCash, "انتقال بانک به صندوق", PaymentOperationCategory.Transfer, PaymentAccountingNature.Transfer, false, true, 5, "برداشت وجه نقد از حساب بانکی به صندوق"),
            (PaymentOperationCodes.TransferBankToBank, "انتقال بانک به بانک", PaymentOperationCategory.Transfer, PaymentAccountingNature.Transfer, false, true, 6, "انتقال وجه بین دو حساب بانکی با امکان ثبت کارمزد"),
            (PaymentOperationCodes.TransferCashierCharge, "شارژ صندوقدار", PaymentOperationCategory.Transfer, PaymentAccountingNature.Transfer, false, true, 7, "تأمین تنخواه / شارژ صندوق صندوقدار از صندوق مرکزی"),

            // 4 default receipt types (Dasht Season 1 Ep 5)
            (PaymentOperationCodes.ReceiveCustomer, "دریافت از مشتری", PaymentOperationCategory.Receipt, PaymentAccountingNature.Asset, false, false, 10, "دریافت وجه یا تسویه فاکتورهای فروش مشتری"),
            (PaymentOperationCodes.ReceiveSupplier, "دریافت از تأمین‌کننده", PaymentOperationCategory.Receipt, PaymentAccountingNature.Liability, false, false, 11, "دریافت وجه بابت برگشت از خرید یا بستانکاری تأمین‌کننده"),
            (PaymentOperationCodes.ReceiveOther, "دریافت سایر", PaymentOperationCategory.Receipt, PaymentAccountingNature.Income, false, false, 12, "سایر دریافت‌های متفرقه و درآمدی"),
            (PaymentOperationCodes.ReceiveCashCharge, "شارژ صندوق", PaymentOperationCategory.Receipt, PaymentAccountingNature.Transfer, false, true, 13, "ثبت شارژ نقدی صندوق بدون نیاز به طرف حساب"),
        };

        var existingCodes = db.PaymentOperationTypes.Select(t => t.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = false;
        foreach (var d in defaults)
        {
            if (existingCodes.Contains(d.Code)) continue;
            db.PaymentOperationTypes.Add(new PaymentOperationType
            {
                Code = d.Code,
                Title = d.Title,
                Category = d.Cat,
                Nature = d.Nat,
                IsExpense = d.IsExp,
                IsAsset = d.IsAsset,
                IsSystem = true,
                IsActive = true,
                SortOrder = d.Sort,
                Description = d.Desc,
                CreatedAt = DateTime.UtcNow,
            });
            added = true;
        }
        if (added) db.SaveChanges();
    }

    public void EnsureSeeded()
    {
        using var db = new NovinDbContext(_dbPath);
        EnsureDefaultTypes(db);
    }

    public List<PaymentOperationTypeRow> GetAll(
        PaymentOperationCategory? category = null,
        bool includeInactive = true,
        string? search = null)
    {
        using var db = new NovinDbContext(_dbPath);
        EnsureDefaultTypes(db);

        var q = db.PaymentOperationTypes
            .Include(t => t.LedgerAccount)
            .Include(t => t.DetailParty)
            .AsQueryable();

        if (category.HasValue) q = q.Where(t => t.Category == category.Value);
        if (!includeInactive) q = q.Where(t => t.IsActive);

        var list = q.OrderBy(t => t.Category).ThenBy(t => t.SortOrder).ThenBy(t => t.Id).ToList();

        var recUsage = db.Receipts.Where(r => r.OperationTypeId != null)
            .GroupBy(r => r.OperationTypeId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        var payUsage = db.Payments.Where(p => p.OperationTypeId != null)
            .GroupBy(p => p.OperationTypeId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var rows = list.Select(t =>
        {
            var count = (recUsage.TryGetValue(t.Id, out var rc) ? rc : 0) + (payUsage.TryGetValue(t.Id, out var pc) ? pc : 0);
            var accLabel = t.LedgerAccount is not null ? $"{t.LedgerAccount.Code} - {t.LedgerAccount.Name}" : "پیش‌فرض سیستم";
            var partyLabel = t.DetailParty is not null ? t.DetailParty.DisplayName : "—";
            return new PaymentOperationTypeRow(
                t,
                VoucherLabels.Category(t.Category),
                VoucherLabels.Nature(t.Nature),
                accLabel,
                partyLabel,
                count);
        }).ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = BankHelper.NormalizeDigits(search).Trim();
            rows = rows.Where(r =>
                r.Entity.Title.Contains(s, StringComparison.OrdinalIgnoreCase)
                || r.Entity.Code.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (r.Entity.Description?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false)
                || r.CategoryLabel.Contains(s, StringComparison.OrdinalIgnoreCase)
                || r.LedgerAccountLabel.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return rows;
    }

    public List<PaymentOperationType> GetForReceipt(bool activeOnly = true)
    {
        using var db = new NovinDbContext(_dbPath);
        EnsureDefaultTypes(db);
        var q = db.PaymentOperationTypes.Include(t => t.LedgerAccount)
            .Where(t => t.Category == PaymentOperationCategory.Receipt);
        if (activeOnly) q = q.Where(t => t.IsActive);
        return q.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToList();
    }

    public List<PaymentOperationType> GetForPayment(bool includeTransfers = true, bool activeOnly = true)
    {
        using var db = new NovinDbContext(_dbPath);
        EnsureDefaultTypes(db);
        var q = db.PaymentOperationTypes.Include(t => t.LedgerAccount)
            .Where(t => t.Category == PaymentOperationCategory.Payment
                        || (includeTransfers && t.Category == PaymentOperationCategory.Transfer));
        if (activeOnly) q = q.Where(t => t.IsActive);
        return q.OrderBy(t => t.Category).ThenBy(t => t.SortOrder).ThenBy(t => t.Id).ToList();
    }

    public PaymentOperationType Save(PaymentOperationTypeUpsertRequest req)
    {
        var title = (req.Title ?? "").Trim();
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("عنوان نوع عملیات الزامی است.");

        using var db = new NovinDbContext(_dbPath);
        EnsureDefaultTypes(db);

        if (req.LedgerAccountId.HasValue)
        {
            var acc = db.Accounts.FirstOrDefault(a => a.Id == req.LedgerAccountId.Value)
                ?? throw new InvalidOperationException("حساب معین انتخاب‌شده یافت نشد.");
            if (acc.IsGroup)
                throw new InvalidOperationException("امکان اتصال نوع پرداخت به حساب گروه وجود ندارد. لطفاً یک حساب معین/تفصیلی انتخاب کنید.");
        }

        PaymentOperationType entity;
        if (req.Id.HasValue)
        {
            entity = db.PaymentOperationTypes.FirstOrDefault(t => t.Id == req.Id.Value)
                ?? throw new InvalidOperationException("نوع عملیات انتخاب‌شده یافت نشد.");
            if (!entity.IsSystem)
            {
                entity.Category = req.Category;
                entity.Nature = req.Nature;
                entity.IsExpense = req.IsExpense;
                entity.IsAsset = req.IsAsset;
            }
            else
            {
                // System types keep their core Code & Category so workflows remain consistent
                entity.Nature = req.Nature;
                entity.IsExpense = req.IsExpense;
                entity.IsAsset = req.IsAsset;
            }
        }
        else
        {
            var code = string.IsNullOrWhiteSpace(req.Code)
                ? $"CUSTOM_{DateTime.UtcNow:yyyyMMddHHmmssfff}"
                : BankHelper.NormalizeDigits(req.Code).Trim().ToUpperInvariant();
            if (db.PaymentOperationTypes.Any(t => t.Code == code))
                throw new InvalidOperationException($"کد «{code}» قبلاً ثبت شده است.");

            entity = new PaymentOperationType
            {
                Code = code,
                Category = req.Category,
                Nature = req.Nature,
                IsExpense = req.IsExpense,
                IsAsset = req.IsAsset,
                IsSystem = false,
                CreatedAt = DateTime.UtcNow,
            };
            db.PaymentOperationTypes.Add(entity);
        }

        var dupTitle = db.PaymentOperationTypes.Any(t => t.Title == title && t.Category == entity.Category && (!req.Id.HasValue || t.Id != req.Id.Value));
        if (dupTitle)
            throw new InvalidOperationException($"نوع عملیات دیگری با عنوان «{title}» در این دسته وجود دارد.");

        entity.Title = title;
        entity.LedgerAccountId = req.LedgerAccountId;
        entity.DetailPartyId = req.DetailPartyId;
        entity.IsActive = req.IsActive;
        entity.SortOrder = req.SortOrder <= 0 ? 50 : req.SortOrder;
        entity.Description = string.IsNullOrWhiteSpace(req.Description) ? null : req.Description.Trim();

        db.SaveChanges();
        return entity;
    }

    public void ToggleActive(int id, bool isActive)
    {
        using var db = new NovinDbContext(_dbPath);
        var entity = db.PaymentOperationTypes.FirstOrDefault(t => t.Id == id)
            ?? throw new InvalidOperationException("نوع عملیات یافت نشد.");
        entity.IsActive = isActive;
        db.SaveChanges();
    }

    public int GetUsageCount(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Receipts.Count(r => r.OperationTypeId == id) + db.Payments.Count(p => p.OperationTypeId == id);
    }

    public void Delete(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        var entity = db.PaymentOperationTypes.FirstOrDefault(t => t.Id == id)
            ?? throw new InvalidOperationException("نوع عملیات یافت نشد.");
        if (entity.IsSystem)
            throw new InvalidOperationException("انواع عملیات پیش‌فرض سیستم قابل حذف نیستند؛ می‌توانید آن‌ها را غیرفعال کنید.");
        var usage = db.Receipts.Count(r => r.OperationTypeId == id) + db.Payments.Count(p => p.OperationTypeId == id);
        if (usage > 0)
            throw new InvalidOperationException($"این نوع عملیات در {PersianNumberHelper.ToPersianDigits(usage.ToString())} رسید/سند قبلی استفاده شده و قابل حذف نیست. می‌توانید آن را غیرفعال کنید.");
        db.PaymentOperationTypes.Remove(entity);
        db.SaveChanges();
    }
}

public sealed record VoucherMethodLineInput(
    VoucherMethodKind Method,
    decimal Amount,
    int? TreasuryAccountId = null,
    int? ExistingCheckId = null,
    bool IsEndorsedCheck = false,
    string? CheckNumber = null,
    string? BankName = null,
    string? BranchName = null,
    string? AccountHolderName = null,
    DateTime? DueDate = null,
    int? PosTerminalId = null,
    int? PosTransactionId = null,
    string? SlipNumber = null,
    DateTime? SlipDate = null,
    string? ReferenceNumber = null,
    DateTime? TransferDate = null,
    string? Description = null);

public sealed record VoucherAllocationInput(
    string TargetType, // SalesInvoice | PurchaseInvoice | SalesReturn | PurchaseReturn
    int TargetId,
    decimal AllocatedAmount,
    string? Description = null);

public sealed record AllocatableTargetRow(
    string TargetType,
    int TargetId,
    int Number,
    DateTime Date,
    decimal Total,
    decimal AlreadySettled,
    decimal Remaining,
    string Label);

public sealed record ReceiptVoucherRequest(
    int FiscalYearId,
    DateTime Date,
    int OperationTypeId,
    int PrimaryTreasuryAccountId,
    int? PartyId,
    int? CustomerId,
    int? SupplierId,
    string? Description,
    string? ReferenceNumber,
    string? AttachmentPath,
    string? CreatedBy,
    string? IdempotencyKey,
    IReadOnlyList<VoucherMethodLineInput> Lines,
    IReadOnlyList<VoucherAllocationInput>? Allocations = null,
    bool AllowOverSettlement = false);

public sealed record PaymentVoucherRequest(
    int FiscalYearId,
    DateTime Date,
    int OperationTypeId,
    int PrimaryTreasuryAccountId,
    int? CounterpartyTreasuryAccountId,
    int? PartyId,
    int? CustomerId,
    int? SupplierId,
    decimal DiscountAmount,
    decimal BankFeeAmount,
    string? Description,
    string? ReferenceNumber,
    string? AttachmentPath,
    string? CreatedBy,
    string? IdempotencyKey,
    IReadOnlyList<VoucherMethodLineInput> Lines,
    IReadOnlyList<VoucherAllocationInput>? Allocations = null,
    bool AllowOverSettlement = false,
    bool AllowNegativeCash = false);

public sealed record TransferOperationRequest(
    int FiscalYearId,
    DateTime Date,
    string OperationCode, // TRF_CASH_TO_BANK | TRF_BANK_TO_CASH | TRF_BANK_TO_BANK | TRF_CASHIER_CHARGE
    int SourceTreasuryAccountId,
    int DestinationTreasuryAccountId,
    decimal Amount,
    decimal BankFeeAmount,
    int? CashierPartyId,
    string? ReferenceNumber,
    string? Description,
    string? AttachmentPath,
    string? CreatedBy,
    string? IdempotencyKey,
    bool AllowNegativeCash = false);

public sealed record TransferOperationResult(
    string TransferGroupId,
    Payment OutgoingPayment,
    Receipt IncomingReceipt,
    AccountingDocument Document);

public sealed record VoucherFilter(
    string? Search = null,
    DateTime? From = null,
    DateTime? To = null,
    int? OperationTypeId = null,
    VoucherMethodKind? Method = null,
    int? TreasuryAccountId = null,
    bool? IsCancelled = null);

public sealed record ReceiptVoucherListRow(
    Receipt Receipt,
    string OperationTypeTitle,
    string OperationCode,
    string PartyName,
    string AccountName,
    string MethodsSummary,
    string StatusLabel,
    int? DocumentNumber,
    int AllocationCount,
    bool IsTransferLinked);

public sealed record PaymentVoucherListRow(
    Payment Payment,
    string OperationTypeTitle,
    string OperationCode,
    string PartyName,
    string AccountName,
    string MethodsSummary,
    string StatusLabel,
    int? DocumentNumber,
    int AllocationCount,
    bool IsTransferLinked);

public sealed record ReceiptVoucherDetails(
    Receipt Receipt,
    string OperationTypeTitle,
    string OperationCode,
    string PartyName,
    string AccountName,
    int? DocumentNumber,
    List<ReceiptVoucherLine> Lines,
    List<VoucherAllocationDisplayRow> Allocations,
    Dictionary<int, string> AccountNames,
    Dictionary<int, string> TerminalNames,
    Dictionary<int, Check> ChecksById);

public sealed record PaymentVoucherDetails(
    Payment Payment,
    string OperationTypeTitle,
    string OperationCode,
    string PartyName,
    string AccountName,
    string? CounterpartyAccountName,
    int? DocumentNumber,
    List<PaymentVoucherLine> Lines,
    List<VoucherAllocationDisplayRow> Allocations,
    Dictionary<int, string> AccountNames,
    Dictionary<int, Check> ChecksById);

public sealed record VoucherAllocationDisplayRow(
    string TargetType,
    int TargetId,
    int DocumentNumber,
    DateTime DocumentDate,
    decimal AllocatedAmount,
    string TargetLabel,
    string? Description);

public class ReceiptVoucherService
{
    private readonly string _dbPath;
    public ReceiptVoucherService(string dbPath) => _dbPath = dbPath;

    public int GetNextReceiptNumber()
    {
        using var db = new NovinDbContext(_dbPath);
        return (db.Receipts.Max(r => (int?)r.ReceiptNumber) ?? 0) + 1;
    }

    public decimal GetTreasuryBalance(int fiscalYearId, int treasuryAccountId)
    {
        using var db = new NovinDbContext(_dbPath);
        return TreasuryBalanceHelper.GetAccountBalance(db, fiscalYearId, treasuryAccountId);
    }

    public List<Check> GetExistingPartyChecks(int fiscalYearId, int? customerId, int? supplierId)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Checks.Include(c => c.Customer).Include(c => c.Supplier)
            .Where(c => c.FiscalYearId == fiscalYearId && c.Type == CheckType.Received && c.Status == CheckStatus.InHand);
        if (customerId.HasValue) q = q.Where(c => c.CustomerId == customerId.Value);
        else if (supplierId.HasValue) q = q.Where(c => c.SupplierId == supplierId.Value);
        return q.OrderBy(c => c.DueDate).ToList();
    }

    public List<AllocatableTargetRow> GetAllocatableTargets(
        int fiscalYearId, string operationCode, int? partyId, int? customerId, int? supplierId)
    {
        using var db = new NovinDbContext(_dbPath);
        var (_, resCustId, resSupId, _, _) = TreasuryBalanceHelper.ResolveParty(db, fiscalYearId, partyId, customerId, supplierId, preferReceivable: true);
        var rows = new List<AllocatableTargetRow>();

        if (operationCode == PaymentOperationCodes.ReceiveCustomer && resCustId.HasValue)
        {
            var invoices = db.SalesInvoices.Include(i => i.Lines)
                .Where(i => i.FiscalYearId == fiscalYearId && i.CustomerId == resCustId.Value && i.Status == InvoiceStatus.Confirmed)
                .OrderBy(i => i.Date).ThenBy(i => i.InvoiceNumber).ToList();
            foreach (var inv in invoices)
            {
                var settled = TreasuryBalanceHelper.GetSalesInvoiceSettled(db, inv.Id);
                var rem = inv.Total - settled;
                if (rem > 0.01m)
                    rows.Add(new("SalesInvoice", inv.Id, inv.InvoiceNumber, inv.Date, inv.Total, settled, rem, $"فاکتور فروش {inv.InvoiceNumber}"));
            }
        }
        else if (operationCode == PaymentOperationCodes.ReceiveSupplier && resSupId.HasValue)
        {
            var returns = db.PurchaseReturns.Include(r => r.Lines)
                .Where(r => r.FiscalYearId == fiscalYearId && r.SupplierId == resSupId.Value && r.Status == ReturnStatus.Confirmed)
                .OrderBy(r => r.Date).ThenBy(r => r.ReturnNumber).ToList();
            foreach (var ret in returns)
            {
                var settled = TreasuryBalanceHelper.GetPurchaseReturnSettled(db, ret.Id);
                var rem = ret.Total - settled;
                if (rem > 0.01m)
                    rows.Add(new("PurchaseReturn", ret.Id, ret.ReturnNumber, ret.Date, ret.Total, settled, rem, $"برگشت از خرید {ret.ReturnNumber}"));
            }
        }

        return rows;
    }

    public Receipt Create(ReceiptVoucherRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var receipt = CreateCore(db, req, existingReceipt: null);
        tx.Commit();
        return receipt;
    }

    public Receipt Update(int receiptId, ReceiptVoucherRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var existing = db.Receipts
            .Include(r => r.Lines)
            .Include(r => r.Allocations)
            .FirstOrDefault(r => r.Id == receiptId)
            ?? throw new InvalidOperationException("رسید دریافت یافت نشد.");

        if (existing.IsCancelled)
            throw new InvalidOperationException("امکان ویرایش رسید ابطال‌شده وجود ندارد.");
        if (!string.IsNullOrWhiteSpace(existing.TransferGroupId))
            throw new InvalidOperationException("این رسید بخشی از یک عملیات انتقالی دوطرفه است و به‌صورت مستقل قابل ویرایش نیست. ابتدا کل انتقال را ابطال کنید.");
        if (existing.Lines.Any(l => l.PosTransactionId.HasValue))
            throw new InvalidOperationException("رسید دارای تراکنش ثبت‌شده کارتخوان (POS) قابل ویرایش مستقیم نیست. برای اصلاح از ابطال استفاده کنید.");

        PostingGuards.EnsureFiscalYearOpen(db, existing.FiscalYearId);

        // Reverse previous document cleanly (preserves audit trail)
        ReverseReceiptEffects(db, existing, req.Date, "اصلاح و جایگزینی با نسخه جدید رسید", req.CreatedBy);

        db.ReceiptVoucherLines.RemoveRange(existing.Lines);
        db.VoucherAllocations.RemoveRange(existing.Allocations);
        existing.Lines.Clear();
        existing.Allocations.Clear();
        db.SaveChanges();

        var updated = CreateCore(db, req, existingReceipt: existing);
        tx.Commit();
        return updated;
    }

    private Receipt CreateCore(NovinDbContext db, ReceiptVoucherRequest req, Receipt? existingReceipt)
    {
        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);
        PaymentOperationTypeService.EnsureDefaultTypes(db);

        if (existingReceipt is null && !string.IsNullOrWhiteSpace(req.IdempotencyKey))
        {
            if (db.Receipts.Any(r => r.IdempotencyKey == req.IdempotencyKey))
                throw new InvalidOperationException("این رسید دریافت قبلاً ثبت شده است (جلوگیری از ثبت تکراری).");
        }

        var opType = db.PaymentOperationTypes.Include(t => t.LedgerAccount)
            .FirstOrDefault(t => t.Id == req.OperationTypeId)
            ?? throw new InvalidOperationException("نوع دریافت انتخاب‌شده یافت نشد.");
        if (!opType.IsActive)
            throw new InvalidOperationException($"نوع عملیات «{opType.Title}» غیرفعال است.");
        if (opType.Category != PaymentOperationCategory.Receipt)
            throw new InvalidOperationException($"نوع عملیات «{opType.Title}» متعلق به رسید دریافت نیست.");

        if (req.Lines is null || req.Lines.Count == 0)
            throw new InvalidOperationException("حداقل یک روش دریافت (نقد، چک، کارتخوان یا فیش واریزی) ثبت کنید.");
        foreach (var l in req.Lines)
        {
            if (l.Amount <= 0m)
                throw new InvalidOperationException($"مبلغ ردیف {VoucherLabels.Method(l.Method)} باید بزرگ‌تر از صفر باشد.");
        }

        var isCashCharge = opType.Code == PaymentOperationCodes.ReceiveCashCharge;
        var totalAmount = req.Lines.Sum(l => l.Amount);

        if (isCashCharge)
        {
            // Strict Dasht rule: شارژ صندوق disables party, check, POS, deposit slip & invoice allocation
            if (req.PartyId.HasValue || req.CustomerId.HasValue || req.SupplierId.HasValue)
                throw new InvalidOperationException("در عملیات «شارژ صندوق» انتخاب طرف حساب مجاز نیست.");
            if (req.Allocations is { Count: > 0 })
                throw new InvalidOperationException("در عملیات «شارژ صندوق» اتصال به فاکتور مجاز نیست.");
            if (req.Lines.Any(l => l.Method != VoucherMethodKind.Cash))
                throw new InvalidOperationException("در عملیات «شارژ صندوق» فقط دریافت نقدی مجاز است.");
        }

        var primaryAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.PrimaryTreasuryAccountId)
            ?? throw new InvalidOperationException("حساب صندوق/بانک انتخاب‌شده یافت نشد.");
        BankHelper.EnsureAccountActive(primaryAcc);
        if (isCashCharge && primaryAcc.Type != TreasuryAccountType.Cash)
            throw new InvalidOperationException("در عملیات «شارژ صندوق»، حساب مقصد باید از نوع صندوق باشد.");

        int? partyId = null, customerId = null, supplierId = null;
        string partyName = "";
        int partyLedgerId = 0;

        if (!isCashCharge)
        {
            if (opType.Code == PaymentOperationCodes.ReceiveCustomer && !req.PartyId.HasValue && !req.CustomerId.HasValue)
                throw new InvalidOperationException("برای دریافت از مشتری، انتخاب مشتری/طرف حساب الزامی است.");
            if (opType.Code == PaymentOperationCodes.ReceiveSupplier && !req.PartyId.HasValue && !req.SupplierId.HasValue)
                throw new InvalidOperationException("برای دریافت از تأمین‌کننده، انتخاب تأمین‌کننده/طرف حساب الزامی است.");

            if (req.PartyId.HasValue || req.CustomerId.HasValue || req.SupplierId.HasValue)
            {
                (partyId, customerId, supplierId, partyName, partyLedgerId) =
                    TreasuryBalanceHelper.ResolveParty(db, req.FiscalYearId, req.PartyId, req.CustomerId, req.SupplierId, preferReceivable: true);
            }
        }

        // Validate allocations
        var allocations = req.Allocations?.Where(a => a.AllocatedAmount > 0m).ToList() ?? new List<VoucherAllocationInput>();
        if (allocations.Count > 0)
        {
            var allocSum = allocations.Sum(a => a.AllocatedAmount);
            if (!req.AllowOverSettlement && allocSum > totalAmount + 0.01m)
                throw new InvalidOperationException("جمع مبلغ تخصیص‌داده‌شده به فاکتورها نمی‌تواند بیشتر از مبلغ کل رسید باشد.");

            foreach (var al in allocations)
            {
                if (al.TargetType == "SalesInvoice")
                {
                    var inv = db.SalesInvoices.Include(i => i.Lines).FirstOrDefault(i => i.Id == al.TargetId)
                        ?? throw new InvalidOperationException("فاکتور فروش انتخاب‌شده یافت نشد.");
                    var rem = inv.Total - TreasuryBalanceHelper.GetSalesInvoiceSettled(db, inv.Id, existingReceipt?.Id);
                    if (!req.AllowOverSettlement && al.AllocatedAmount > rem + 0.01m)
                        throw new InvalidOperationException($"مبلغ تخصیص‌یافته به فاکتور فروش {inv.InvoiceNumber} بیشتر از مانده قابل تسویه ({PersianNumberHelper.FormatMoney(rem)}) است.");
                }
                else if (al.TargetType == "PurchaseReturn")
                {
                    var ret = db.PurchaseReturns.Include(r => r.Lines).FirstOrDefault(r => r.Id == al.TargetId)
                        ?? throw new InvalidOperationException("سند برگشت از خرید انتخاب‌شده یافت نشد.");
                    var rem = ret.Total - TreasuryBalanceHelper.GetPurchaseReturnSettled(db, ret.Id, existingReceipt?.Id);
                    if (!req.AllowOverSettlement && al.AllocatedAmount > rem + 0.01m)
                        throw new InvalidOperationException($"مبلغ تخصیص‌یافته به برگشت از خرید {ret.ReturnNumber} بیشتر از مانده ({PersianNumberHelper.FormatMoney(rem)}) است.");
                }
            }
        }

        // Determine credit ledger account
        int creditAccountId;
        if (isCashCharge)
        {
            // Capital / owner fund injection or general funding ledger (3100 سرمایه)
            creditAccountId = opType.LedgerAccountId
                ?? db.Accounts.FirstOrDefault(a => a.FiscalYearId == req.FiscalYearId && a.Code == "3100")?.Id
                ?? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "4200").Id;
        }
        else if (opType.Code == PaymentOperationCodes.ReceiveCustomer || opType.Code == PaymentOperationCodes.ReceiveSupplier)
        {
            creditAccountId = partyLedgerId > 0
                ? partyLedgerId
                : (opType.LedgerAccountId ?? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "1210").Id);
        }
        else
        {
            creditAccountId = opType.LedgerAccountId
                ?? (partyLedgerId > 0 ? partyLedgerId : db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "4200").Id);
        }

        var now = DateTime.UtcNow;
        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();
        var desc = string.IsNullOrWhiteSpace(req.Description)
            ? (string.IsNullOrWhiteSpace(partyName) ? opType.Title : $"{opType.Title} - {partyName}")
            : req.Description.Trim();

        Receipt receipt;
        if (existingReceipt is null)
        {
            var nextNo = (db.Receipts.Max(r => (int?)r.ReceiptNumber) ?? 0) + 1;
            receipt = new Receipt
            {
                ReceiptNumber = nextNo,
                CreatedBy = user,
                CreatedAt = now,
            };
            db.Receipts.Add(receipt);
        }
        else
        {
            receipt = existingReceipt;
        }

        receipt.Date = req.Date;
        receipt.TreasuryAccountId = primaryAcc.Id;
        receipt.Amount = totalAmount;
        receipt.Type = VoucherLabels.ToLegacyType(req.Lines.Select(l => l.Method));
        receipt.Description = desc;
        receipt.CustomerId = customerId;
        receipt.SupplierId = supplierId;
        receipt.PartyId = partyId;
        receipt.OperationTypeId = opType.Id;
        receipt.SalesInvoiceId = allocations.Count == 1 && allocations[0].TargetType == "SalesInvoice" ? allocations[0].TargetId : null;
        receipt.PurchaseReturnId = allocations.Count == 1 && allocations[0].TargetType == "PurchaseReturn" ? allocations[0].TargetId : null;
        receipt.ReferenceNumber = string.IsNullOrWhiteSpace(req.ReferenceNumber) ? null : BankHelper.NormalizeDigits(req.ReferenceNumber).Trim();
        receipt.AttachmentPath = string.IsNullOrWhiteSpace(req.AttachmentPath) ? null : req.AttachmentPath.Trim();
        receipt.IdempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? null : req.IdempotencyKey.Trim();
        receipt.IsCancelled = false;
        receipt.CancelledAt = null;
        receipt.CancelReason = null;
        receipt.FiscalYearId = req.FiscalYearId;

        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>();
        var createdBankTxns = new List<BankTransaction>();
        var posTxnsToLink = new List<(PosTransaction Txn, BankTransaction? Bt)>();
        var firstPosLine = req.Lines.FirstOrDefault(l => l.Method == VoucherMethodKind.Pos && l.PosTerminalId.HasValue);
        receipt.PosTerminalId = firstPosLine?.PosTerminalId;
        receipt.PosTransactionId = firstPosLine?.PosTransactionId;

        foreach (var line in req.Lines)
        {
            var lineDesc = string.IsNullOrWhiteSpace(line.Description) ? desc : line.Description.Trim();
            var lineRef = string.IsNullOrWhiteSpace(line.ReferenceNumber) ? null : BankHelper.NormalizeDigits(line.ReferenceNumber).Trim();

            switch (line.Method)
            {
                case VoucherMethodKind.Cash:
                {
                    var cashAcc = line.TreasuryAccountId.HasValue
                        ? db.TreasuryAccounts.FirstOrDefault(t => t.Id == line.TreasuryAccountId.Value)
                        : primaryAcc;
                    if (cashAcc is null || cashAcc.Type != TreasuryAccountType.Cash)
                        throw new InvalidOperationException("برای دریافت نقدی انتخاب یک صندوق معتبر و فعال الزامی است.");
                    BankHelper.EnsureAccountActive(cashAcc);

                    journal.Add(new(cashAcc.LedgerAccountId, line.Amount, 0m, $"دریافت نقدی - رسید {receipt.ReceiptNumber}: {lineDesc}"));
                    db.ReceiptVoucherLines.Add(new ReceiptVoucherLine
                    {
                        ReceiptId = receipt.Id,
                        Method = VoucherMethodKind.Cash,
                        Amount = line.Amount,
                        TreasuryAccountId = cashAcc.Id,
                        ReferenceNumber = lineRef,
                        Description = lineDesc,
                    });
                    break;
                }
                case VoucherMethodKind.Check:
                {
                    if (customerId.HasValue)
                    {
                        var cust = db.Customers.First(c => c.Id == customerId.Value);
                        var party = cust.PartyId.HasValue ? db.Parties.FirstOrDefault(p => p.Id == cust.PartyId.Value) : null;
                        if (!(party?.AllowCheckReceipt ?? cust.AllowCheckReceipt))
                            throw new InvalidOperationException($"دریافت چک از «{party?.DisplayName ?? cust.Name}» مجاز نیست.");
                    }

                    Check check;
                    var notesReceivable = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "1211");
                    if (line.ExistingCheckId.HasValue)
                    {
                        check = db.Checks.FirstOrDefault(c => c.Id == line.ExistingCheckId.Value)
                            ?? throw new InvalidOperationException("چک انتخاب‌شده یافت نشد.");
                        if (check.Type != CheckType.Received || check.Status != CheckStatus.InHand)
                            throw new InvalidOperationException("فقط چک دریافتیِ در دسترس (نزد صندوق) قابل اتصال است.");
                        if (Math.Abs(check.Amount - line.Amount) > 0.01m)
                            throw new InvalidOperationException("مبلغ ردیف چک با مبلغ واقعی چک انتخاب‌شده برابر نیست.");
                        if (check.ReceivableDocumentId.HasValue)
                            throw new InvalidOperationException($"چک شماره {check.CheckNumber} قبلاً در سند دیگری ثبت شده است.");
                    }
                    else
                    {
                        var chkNo = BankHelper.NormalizeDigits(line.CheckNumber ?? "").Trim();
                        if (string.IsNullOrWhiteSpace(chkNo))
                            throw new InvalidOperationException("شماره چک الزامی است.");
                        var dueDate = line.DueDate ?? req.Date;
                        check = new Check
                        {
                            Type = CheckType.Received,
                            Status = CheckStatus.InHand,
                            CheckNumber = chkNo,
                            BankName = string.IsNullOrWhiteSpace(line.BankName) ? null : line.BankName.Trim(),
                            Amount = line.Amount,
                            IssueDate = req.Date,
                            DueDate = dueDate,
                            CustomerId = customerId,
                            SupplierId = supplierId,
                            Description = string.Join(" | ", new[]
                            {
                                string.IsNullOrWhiteSpace(line.BranchName) ? null : $"شعبه: {line.BranchName.Trim()}",
                                string.IsNullOrWhiteSpace(line.AccountHolderName) ? null : $"صاحب حساب: {line.AccountHolderName.Trim()}",
                                lineDesc
                            }.Where(s => !string.IsNullOrWhiteSpace(s))),
                            FiscalYearId = req.FiscalYearId,
                        };
                        db.Checks.Add(check);
                        db.SaveChanges();
                        BankHelper.RecordCheckStatusHistory(db, check.Id, req.Date, null, CheckStatus.InHand, null, null,
                            $"ثبت چک دریافتی {check.CheckNumber} از طریق رسید دریافت {receipt.ReceiptNumber}", user);
                    }

                    journal.Add(new(notesReceivable.Id, line.Amount, 0m,
                        $"دریافت چک {check.CheckNumber} - رسید {receipt.ReceiptNumber}",
                        CustomerId: customerId, SupplierId: supplierId, PartyId: partyId));

                    db.ReceiptVoucherLines.Add(new ReceiptVoucherLine
                    {
                        ReceiptId = receipt.Id,
                        Method = VoucherMethodKind.Check,
                        Amount = line.Amount,
                        CheckId = check.Id,
                        ReferenceNumber = check.CheckNumber,
                        BankName = check.BankName ?? line.BankName,
                        BranchName = line.BranchName,
                        AccountHolderName = line.AccountHolderName,
                        DueDate = check.DueDate,
                        Description = lineDesc,
                    });
                    break;
                }
                case VoucherMethodKind.Pos:
                {
                    if (!line.PosTerminalId.HasValue)
                        throw new InvalidOperationException("برای دریافت از کارتخوان، انتخاب دستگاه POS الزامی است.");
                    var terminal = db.PosTerminals.Include(t => t.TreasuryAccount)
                        .FirstOrDefault(t => t.Id == line.PosTerminalId.Value)
                        ?? throw new InvalidOperationException("دستگاه کارتخوان انتخاب‌شده یافت نشد.");
                    if (!terminal.IsActive)
                        throw new InvalidOperationException($"دستگاه کارتخوان «{terminal.Name}» غیرفعال است.");
                    BankHelper.EnsureAccountActive(terminal.TreasuryAccount);

                    PosTransaction? posTxn = null;
                    if (line.PosTransactionId.HasValue)
                    {
                        posTxn = db.PosTransactions.FirstOrDefault(x => x.Id == line.PosTransactionId.Value)
                            ?? throw new InvalidOperationException("تراکنش کارتخوان متصل یافت نشد.");
                        if (posTxn.IsLinked)
                            throw new InvalidOperationException("این تراکنش کارتخوان قبلاً به رسید یا فاکتور دیگری متصل شده است.");
                        if (posTxn.Status != PosTransactionStatus.Succeeded)
                            throw new InvalidOperationException("فقط تراکنش‌های موفق کارتخوان قابل ثبت در رسید هستند.");
                        lineRef ??= posTxn.ReferenceNumber ?? posTxn.TraceNumber;
                    }

                    journal.Add(new(terminal.TreasuryAccount.LedgerAccountId, line.Amount, 0m,
                        $"دریافت کارتخوان ({terminal.Name}) - رسید {receipt.ReceiptNumber}: {lineDesc}"));

                    var bt = new BankTransaction
                    {
                        TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                        Date = req.Date,
                        TreasuryAccountId = terminal.TreasuryAccountId,
                        Type = partyId.HasValue || customerId.HasValue || supplierId.HasValue
                            ? BankTransactionType.PartyReceipt
                            : BankTransactionType.Receipt,
                        Direction = BankTransactionDirection.In,
                        Amount = line.Amount,
                        ReferenceNumber = lineRef,
                        Description = $"کارتخوان {terminal.Name} — رسید {receipt.ReceiptNumber}: {lineDesc}",
                        PartyId = partyId,
                        CustomerId = customerId,
                        SupplierId = supplierId,
                        ReceiptId = receipt.Id,
                        PosTerminalId = terminal.Id,
                        PosTransactionId = posTxn?.Id,
                        AttachmentPath = receipt.AttachmentPath,
                        FiscalYearId = req.FiscalYearId,
                        CreatedBy = user,
                        CreatedAt = now,
                    };
                    db.BankTransactions.Add(bt);
                    createdBankTxns.Add(bt);

                    if (posTxn is not null)
                        posTxnsToLink.Add((posTxn, bt));

                    db.ReceiptVoucherLines.Add(new ReceiptVoucherLine
                    {
                        ReceiptId = receipt.Id,
                        Method = VoucherMethodKind.Pos,
                        Amount = line.Amount,
                        TreasuryAccountId = terminal.TreasuryAccountId,
                        PosTerminalId = terminal.Id,
                        PosTransactionId = posTxn?.Id,
                        ReferenceNumber = lineRef,
                        Description = lineDesc,
                    });
                    break;
                }
                case VoucherMethodKind.DepositSlip:
                case VoucherMethodKind.BankTransfer:
                {
                    var bankAcc = line.TreasuryAccountId.HasValue
                        ? db.TreasuryAccounts.FirstOrDefault(t => t.Id == line.TreasuryAccountId.Value)
                        : primaryAcc;
                    if (bankAcc is null || bankAcc.Type != TreasuryAccountType.Bank)
                        throw new InvalidOperationException("برای فیش واریزی/حواله بانکی، انتخاب حساب بانکی مقصد معتبر الزامی است.");
                    BankHelper.EnsureAccountActive(bankAcc);

                    var slipNo = string.IsNullOrWhiteSpace(line.SlipNumber) ? lineRef : BankHelper.NormalizeDigits(line.SlipNumber).Trim();
                    journal.Add(new(bankAcc.LedgerAccountId, line.Amount, 0m,
                        $"فیش/حواله به {bankAcc.Name} - رسید {receipt.ReceiptNumber}: {lineDesc}"));

                    var bt = new BankTransaction
                    {
                        TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                        Date = line.SlipDate ?? req.Date,
                        TreasuryAccountId = bankAcc.Id,
                        Type = partyId.HasValue || customerId.HasValue || supplierId.HasValue
                            ? BankTransactionType.PartyReceipt
                            : BankTransactionType.Receipt,
                        Direction = BankTransactionDirection.In,
                        Amount = line.Amount,
                        ReferenceNumber = slipNo,
                        Description = $"فیش/حواله بانکی — رسید {receipt.ReceiptNumber}: {lineDesc}",
                        PartyId = partyId,
                        CustomerId = customerId,
                        SupplierId = supplierId,
                        ReceiptId = receipt.Id,
                        AttachmentPath = receipt.AttachmentPath,
                        FiscalYearId = req.FiscalYearId,
                        CreatedBy = user,
                        CreatedAt = now,
                    };
                    db.BankTransactions.Add(bt);
                    createdBankTxns.Add(bt);

                    db.ReceiptVoucherLines.Add(new ReceiptVoucherLine
                    {
                        ReceiptId = receipt.Id,
                        Method = line.Method,
                        Amount = line.Amount,
                        TreasuryAccountId = bankAcc.Id,
                        SlipNumber = slipNo,
                        SlipDate = line.SlipDate ?? req.Date,
                        ReferenceNumber = slipNo,
                        Description = lineDesc,
                    });
                    break;
                }
                default:
                    throw new InvalidOperationException($"روش دریافت «{VoucherLabels.Method(line.Method)}» در رسید دریافت پشتیبانی نمی‌شود.");
            }
        }

        journal.Add(new(creditAccountId, 0m, totalAmount, desc,
            CustomerId: customerId, SupplierId: supplierId, PartyId: partyId));

        PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
        var docNo = PostingGuards.NextDocNumber(db, req.FiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNo, req.Date, $"رسید دریافت {receipt.ReceiptNumber} - {desc}",
            req.FiscalYearId, journal, isAutomatic: true, "Receipt", receipt.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        receipt.AccountingDocumentId = doc.Id;
        foreach (var bt in createdBankTxns)
            bt.AccountingDocumentId = doc.Id;
        db.SaveChanges();

        // Update newly attached checks ReceivableDocumentId
        var attachedCheckIds = db.ReceiptVoucherLines
            .Where(l => l.ReceiptId == receipt.Id && l.CheckId != null)
            .Select(l => l.CheckId!.Value).ToList();
        foreach (var chkId in attachedCheckIds)
        {
            var chk = db.Checks.First(c => c.Id == chkId);
            if (!chk.ReceivableDocumentId.HasValue)
                chk.ReceivableDocumentId = doc.Id;
        }

        foreach (var (posTxn, bt) in posTxnsToLink)
        {
            posTxn.IsLinked = true;
            posTxn.RequiresRecovery = false;
            posTxn.ReceiptId = receipt.Id;
            posTxn.BankTransactionId = bt?.Id;
            posTxn.AccountingDocumentId = doc.Id;
        }

        foreach (var al in allocations)
        {
            db.VoucherAllocations.Add(new VoucherAllocation
            {
                ReceiptId = receipt.Id,
                SalesInvoiceId = al.TargetType == "SalesInvoice" ? al.TargetId : null,
                PurchaseReturnId = al.TargetType == "PurchaseReturn" ? al.TargetId : null,
                AllocatedAmount = al.AllocatedAmount,
                Description = al.Description,
            });
        }

        BankHelper.LogAudit(db, user, existingReceipt is null ? "ReceiptVoucher.Create" : "ReceiptVoucher.Update",
            $"ثبت رسید دریافت {receipt.ReceiptNumber} ({opType.Title}) مبلغ {totalAmount:N0}");
        db.SaveChanges();
        return receipt;
    }

    public AccountingDocument Cancel(int receiptId, DateTime cancelDate, string reason, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var receipt = db.Receipts.Include(r => r.Lines).FirstOrDefault(r => r.Id == receiptId)
            ?? throw new InvalidOperationException("رسید دریافت یافت نشد.");
        if (receipt.IsCancelled)
            throw new InvalidOperationException("این رسید دریافت قبلاً ابطال شده است.");
        PostingGuards.EnsureFiscalYearOpen(db, receipt.FiscalYearId);

        AccountingDocument reversal;
        if (!string.IsNullOrWhiteSpace(receipt.TransferGroupId))
        {
            reversal = PaymentVoucherService.CancelTransferGroupCore(db, receipt.TransferGroupId, cancelDate, reason, username);
        }
        else
        {
            reversal = ReverseReceiptEffects(db, receipt, cancelDate, reason, username);
        }

        tx.Commit();
        return reversal;
    }

    internal static AccountingDocument ReverseReceiptEffects(
        NovinDbContext db, Receipt receipt, DateTime cancelDate, string reason, string? username)
    {
        var docId = receipt.AccountingDocumentId
            ?? db.Documents.Where(d => d.ReferenceType == "Receipt" && d.ReferenceId == receipt.Id && d.ReversalOfDocumentId == null)
                .OrderByDescending(d => d.Id).Select(d => (int?)d.Id).FirstOrDefault();

        AccountingDocument reversal;
        if (docId.HasValue)
        {
            var original = db.Documents.Include(d => d.Lines).First(d => d.Id == docId.Value);
            var revNo = PostingGuards.NextDocNumber(db, receipt.FiscalYearId);
            reversal = new AccountingEngine().CreateReversal(original, revNo, cancelDate);
            original.Status = DocumentStatus.Reversed;
            db.Documents.Add(reversal);
            db.SaveChanges();
        }
        else
        {
            throw new InvalidOperationException("سند حسابداری مرتبط با این رسید یافت نشد.");
        }

        var now = DateTime.UtcNow;
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال دستی توسط کاربر" : reason.Trim();
        receipt.IsCancelled = true;
        receipt.CancelledAt = now;
        receipt.CancelReason = cleanReason;

        var bts = db.BankTransactions.Where(t => t.ReceiptId == receipt.Id && !t.IsCancelled).ToList();
        foreach (var bt in bts)
        {
            bt.IsCancelled = true;
            bt.CancelledAt = now;
            bt.CancelReason = cleanReason;
        }

        var checkIds = receipt.Lines.Where(l => l.CheckId.HasValue).Select(l => l.CheckId!.Value).Distinct().ToList();
        foreach (var cid in checkIds)
        {
            var chk = db.Checks.FirstOrDefault(c => c.Id == cid);
            if (chk is not null && chk.Status == CheckStatus.InHand && chk.ReceivableDocumentId == docId)
            {
                var from = chk.Status;
                chk.Status = CheckStatus.Cancelled;
                BankHelper.RecordCheckStatusHistory(db, chk.Id, cancelDate, from, CheckStatus.Cancelled, chk.TreasuryAccountId, reversal.Id,
                    $"ابطال چک در اثر ابطال رسید دریافت {receipt.ReceiptNumber} - {cleanReason}", username);
            }
        }

        BankHelper.LogAudit(db, username, "ReceiptVoucher.Cancel",
            $"ابطال رسید دریافت {receipt.ReceiptNumber} و صدور سند معکوس {reversal.DocumentNumber} — {cleanReason}");
        db.SaveChanges();
        return reversal;
    }

    public List<ReceiptVoucherListRow> GetAll(int fiscalYearId, VoucherFilter? filter = null)
    {
        using var db = new NovinDbContext(_dbPath);
        PaymentOperationTypeService.EnsureDefaultTypes(db);

        var q = db.Receipts
            .Include(r => r.TreasuryAccount)
            .Include(r => r.OperationType)
            .Include(r => r.Party)
            .Include(r => r.Customer)
            .Include(r => r.Supplier)
            .Include(r => r.Lines)
            .Include(r => r.Allocations)
            .Where(r => r.FiscalYearId == fiscalYearId);

        if (filter is not null)
        {
            if (filter.From.HasValue) q = q.Where(r => r.Date >= filter.From.Value.Date);
            if (filter.To.HasValue) q = q.Where(r => r.Date <= filter.To.Value.Date.AddDays(1).AddTicks(-1));
            if (filter.OperationTypeId.HasValue) q = q.Where(r => r.OperationTypeId == filter.OperationTypeId.Value);
            if (filter.TreasuryAccountId.HasValue)
                q = q.Where(r => r.TreasuryAccountId == filter.TreasuryAccountId.Value
                                 || r.Lines.Any(l => l.TreasuryAccountId == filter.TreasuryAccountId.Value));
            if (filter.IsCancelled.HasValue) q = q.Where(r => r.IsCancelled == filter.IsCancelled.Value);
        }

        var receipts = q.OrderByDescending(r => r.Date).ThenByDescending(r => r.ReceiptNumber).ToList();
        var docIds = receipts.Where(r => r.AccountingDocumentId.HasValue).Select(r => r.AccountingDocumentId!.Value).Distinct().ToList();
        var docNums = db.Documents.Where(d => docIds.Contains(d.Id)).ToDictionary(d => d.Id, d => d.DocumentNumber);

        var legacyDocs = db.Documents
            .Where(d => d.FiscalYearId == fiscalYearId && d.ReferenceType == "Receipt" && d.ReferenceId != null && d.ReversalOfDocumentId == null)
            .Select(d => new { RefId = d.ReferenceId!.Value, d.DocumentNumber })
            .ToList()
            .GroupBy(x => x.RefId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.DocumentNumber).Last().DocumentNumber);

        var rows = new List<ReceiptVoucherListRow>();
        foreach (var r in receipts)
        {
            if (filter?.Method.HasValue == true)
            {
                var hasMethod = r.Lines.Count > 0
                    ? r.Lines.Any(l => l.Method == filter.Method.Value)
                    : MapLegacyMethod(r.Type) == filter.Method.Value;
                if (!hasMethod) continue;
            }

            var methodsSummary = r.Lines.Count > 0
                ? string.Join("، ", r.Lines.Select(l => VoucherLabels.Method(l.Method)).Distinct())
                : VoucherLabels.LegacyType(r.Type);
            var partyName = r.Party?.DisplayName ?? r.Customer?.Name ?? r.Supplier?.Name ?? "—";
            var opTitle = r.OperationType?.Title ?? (r.CustomerId.HasValue ? "دریافت از مشتری" : r.SupplierId.HasValue ? "دریافت از تأمین‌کننده" : "دریافت عمومی");
            var opCode = r.OperationType?.Code ?? "";
            int? docNum = r.AccountingDocumentId.HasValue && docNums.TryGetValue(r.AccountingDocumentId.Value, out var dn)
                ? dn
                : (legacyDocs.TryGetValue(r.Id, out var ldn) ? ldn : (int?)null);

            rows.Add(new ReceiptVoucherListRow(
                r, opTitle, opCode, partyName, r.TreasuryAccount?.Name ?? "—",
                methodsSummary, VoucherLabels.Status(r.IsCancelled), docNum,
                r.Allocations.Count + (r.SalesInvoiceId.HasValue && r.Allocations.Count == 0 ? 1 : 0),
                !string.IsNullOrWhiteSpace(r.TransferGroupId)));
        }

        if (!string.IsNullOrWhiteSpace(filter?.Search))
        {
            var s = BankHelper.NormalizeDigits(filter.Search).Trim();
            rows = rows.Where(x =>
                x.Receipt.ReceiptNumber.ToString().Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.PartyName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.AccountName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.OperationTypeTitle.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.Receipt.Description.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (x.Receipt.ReferenceNumber?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false)
                || VoucherLabels.FormatJalali(x.Receipt.Date).Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return rows;
    }

    public ReceiptVoucherDetails GetDetails(int receiptId)
    {
        using var db = new NovinDbContext(_dbPath);
        var r = db.Receipts
            .Include(x => x.TreasuryAccount)
            .Include(x => x.OperationType)
            .Include(x => x.Party)
            .Include(x => x.Customer)
            .Include(x => x.Supplier)
            .Include(x => x.Lines)
            .Include(x => x.Allocations)
            .FirstOrDefault(x => x.Id == receiptId)
            ?? throw new InvalidOperationException("رسید دریافت یافت نشد.");

        var docNum = r.AccountingDocumentId.HasValue
            ? db.Documents.Where(d => d.Id == r.AccountingDocumentId.Value).Select(d => (int?)d.DocumentNumber).FirstOrDefault()
            : db.Documents.Where(d => d.ReferenceType == "Receipt" && d.ReferenceId == r.Id && d.ReversalOfDocumentId == null)
                .OrderByDescending(d => d.Id).Select(d => (int?)d.DocumentNumber).FirstOrDefault();

        var accNames = db.TreasuryAccounts.ToDictionary(t => t.Id, t => t.Name);
        var termNames = db.PosTerminals.ToDictionary(t => t.Id, t => t.Name);
        var checkIds = r.Lines.Where(l => l.CheckId.HasValue).Select(l => l.CheckId!.Value).Distinct().ToList();
        var checks = db.Checks.Where(c => checkIds.Contains(c.Id)).ToDictionary(c => c.Id);

        var allocRows = new List<VoucherAllocationDisplayRow>();
        foreach (var al in r.Allocations)
        {
            if (al.SalesInvoiceId.HasValue)
            {
                var inv = db.SalesInvoices.FirstOrDefault(i => i.Id == al.SalesInvoiceId.Value);
                if (inv is not null)
                    allocRows.Add(new("SalesInvoice", inv.Id, inv.InvoiceNumber, inv.Date, al.AllocatedAmount, $"فاکتور فروش {inv.InvoiceNumber}", al.Description));
            }
            else if (al.PurchaseReturnId.HasValue)
            {
                var ret = db.PurchaseReturns.FirstOrDefault(x => x.Id == al.PurchaseReturnId.Value);
                if (ret is not null)
                    allocRows.Add(new("PurchaseReturn", ret.Id, ret.ReturnNumber, ret.Date, al.AllocatedAmount, $"برگشت از خرید {ret.ReturnNumber}", al.Description));
            }
        }
        if (allocRows.Count == 0 && r.SalesInvoiceId.HasValue)
        {
            var inv = db.SalesInvoices.FirstOrDefault(i => i.Id == r.SalesInvoiceId.Value);
            if (inv is not null)
                allocRows.Add(new("SalesInvoice", inv.Id, inv.InvoiceNumber, inv.Date, r.Amount, $"فاکتور فروش {inv.InvoiceNumber}", "تسویه مستقیم فاکتور"));
        }

        var partyName = r.Party?.DisplayName ?? r.Customer?.Name ?? r.Supplier?.Name ?? "—";
        var opTitle = r.OperationType?.Title ?? "دریافت عمومی";
        var opCode = r.OperationType?.Code ?? "";

        return new ReceiptVoucherDetails(r, opTitle, opCode, partyName, r.TreasuryAccount?.Name ?? "—",
            docNum, r.Lines, allocRows, accNames, termNames, checks);
    }

    internal static VoucherMethodKind MapLegacyMethod(ReceiptPaymentType t) => t switch
    {
        ReceiptPaymentType.Cash => VoucherMethodKind.Cash,
        ReceiptPaymentType.Check => VoucherMethodKind.Check,
        ReceiptPaymentType.Pos => VoucherMethodKind.Pos,
        ReceiptPaymentType.BankTransfer => VoucherMethodKind.BankTransfer,
        _ => VoucherMethodKind.Other,
    };
}

public class PaymentVoucherService
{
    private readonly string _dbPath;
    public PaymentVoucherService(string dbPath) => _dbPath = dbPath;

    public int GetNextPaymentNumber()
    {
        using var db = new NovinDbContext(_dbPath);
        return (db.Payments.Max(p => (int?)p.PaymentNumber) ?? 0) + 1;
    }

    public decimal GetTreasuryBalance(int fiscalYearId, int treasuryAccountId)
    {
        using var db = new NovinDbContext(_dbPath);
        return TreasuryBalanceHelper.GetAccountBalance(db, fiscalYearId, treasuryAccountId);
    }

    public List<Check> GetInHandReceivedChecks(int fiscalYearId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Checks.Include(c => c.Customer).Include(c => c.Supplier)
            .Where(c => c.FiscalYearId == fiscalYearId && c.Type == CheckType.Received && c.Status == CheckStatus.InHand)
            .OrderBy(c => c.DueDate).ToList();
    }

    public List<AllocatableTargetRow> GetAllocatableTargets(
        int fiscalYearId, string operationCode, int? partyId, int? customerId, int? supplierId)
    {
        using var db = new NovinDbContext(_dbPath);
        var (_, resCustId, resSupId, _, _) = TreasuryBalanceHelper.ResolveParty(db, fiscalYearId, partyId, customerId, supplierId, preferReceivable: false);
        var rows = new List<AllocatableTargetRow>();

        if (operationCode == PaymentOperationCodes.PaySupplier && resSupId.HasValue)
        {
            var invoices = db.PurchaseInvoices.Include(i => i.Lines)
                .Where(i => i.FiscalYearId == fiscalYearId && i.SupplierId == resSupId.Value && i.Status == InvoiceStatus.Confirmed)
                .OrderBy(i => i.Date).ThenBy(i => i.InvoiceNumber).ToList();
            foreach (var inv in invoices)
            {
                var settled = TreasuryBalanceHelper.GetPurchaseInvoiceSettled(db, inv.Id);
                var rem = inv.Total - settled;
                if (rem > 0.01m)
                    rows.Add(new("PurchaseInvoice", inv.Id, inv.InvoiceNumber, inv.Date, inv.Total, settled, rem, $"فاکتور خرید {inv.InvoiceNumber}"));
            }
        }
        else if (operationCode == PaymentOperationCodes.PayCustomer && resCustId.HasValue)
        {
            var returns = db.SalesReturns.Include(r => r.Lines)
                .Where(r => r.FiscalYearId == fiscalYearId && r.CustomerId == resCustId.Value && r.Status == ReturnStatus.Confirmed)
                .OrderBy(r => r.Date).ThenBy(r => r.ReturnNumber).ToList();
            foreach (var ret in returns)
            {
                var settled = TreasuryBalanceHelper.GetSalesReturnSettled(db, ret.Id);
                var rem = ret.Total - settled;
                if (rem > 0.01m)
                    rows.Add(new("SalesReturn", ret.Id, ret.ReturnNumber, ret.Date, ret.Total, settled, rem, $"برگشت از فروش {ret.ReturnNumber}"));
            }
        }

        return rows;
    }

    public TransferOperationResult ExecuteTransfer(TransferOperationRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var result = ExecuteTransferCore(db, req);
        tx.Commit();
        return result;
    }

    internal static TransferOperationResult ExecuteTransferCore(NovinDbContext db, TransferOperationRequest req)
    {
        if (req.Amount <= 0m)
            throw new InvalidOperationException("مبلغ انتقال باید بزرگ‌تر از صفر باشد.");
        if (req.BankFeeAmount < 0m)
            throw new InvalidOperationException("مبلغ کارمزد بانکی نمی‌تواند منفی باشد.");

        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);
        PaymentOperationTypeService.EnsureDefaultTypes(db);

        if (!string.IsNullOrWhiteSpace(req.IdempotencyKey))
        {
            if (db.Payments.Any(p => p.IdempotencyKey == req.IdempotencyKey)
                || db.Receipts.Any(r => r.IdempotencyKey == req.IdempotencyKey))
                throw new InvalidOperationException("این عملیات انتقال قبلاً ثبت شده است (جلوگیری از ثبت تکراری).");
        }

        var opType = db.PaymentOperationTypes.FirstOrDefault(t => t.Code == req.OperationCode)
            ?? throw new InvalidOperationException("نوع عملیات انتقال یافت نشد.");
        if (!opType.IsActive)
            throw new InvalidOperationException($"نوع عملیات «{opType.Title}» غیرفعال است.");

        var src = db.TreasuryAccounts.Include(t => t.LedgerAccount).FirstOrDefault(t => t.Id == req.SourceTreasuryAccountId)
            ?? throw new InvalidOperationException("حساب مبدأ یافت نشد.");
        var dst = db.TreasuryAccounts.Include(t => t.LedgerAccount).FirstOrDefault(t => t.Id == req.DestinationTreasuryAccountId)
            ?? throw new InvalidOperationException("حساب مقصد یافت نشد.");
        BankHelper.EnsureAccountActive(src);
        BankHelper.EnsureAccountActive(dst);

        if (src.Id == dst.Id)
            throw new InvalidOperationException("حساب مبدأ و مقصد نمی‌توانند یکسان باشند.");
        if (src.LedgerAccountId == dst.LedgerAccountId)
            throw new InvalidOperationException("حساب مبدأ و مقصد هر دو به یک حساب معین واحد متصل‌اند. لطفاً حساب‌های با معین مستقل انتخاب کنید.");

        // Validate source/dest types per Dasht transfer kind
        switch (req.OperationCode)
        {
            case PaymentOperationCodes.TransferCashToBank:
                if (src.Type != TreasuryAccountType.Cash || dst.Type != TreasuryAccountType.Bank)
                    throw new InvalidOperationException("در انتقال صندوق به بانک، مبدأ باید صندوق و مقصد باید حساب بانکی باشد.");
                break;
            case PaymentOperationCodes.TransferBankToCash:
                if (src.Type != TreasuryAccountType.Bank || dst.Type != TreasuryAccountType.Cash)
                    throw new InvalidOperationException("در انتقال بانک به صندوق، مبدأ باید حساب بانکی و مقصد باید صندوق باشد.");
                break;
            case PaymentOperationCodes.TransferBankToBank:
                if (src.Type != TreasuryAccountType.Bank || dst.Type != TreasuryAccountType.Bank)
                    throw new InvalidOperationException("در انتقال بانک به بانک، هر دو حساب مبدأ و مقصد باید بانکی باشند.");
                break;
            case PaymentOperationCodes.TransferCashierCharge:
                if (src.Type != TreasuryAccountType.Cash || dst.Type != TreasuryAccountType.Cash)
                    throw new InvalidOperationException("در عملیات شارژ صندوقدار، صندوق مرکزی و صندوق صندوقدار باید هر دو از نوع صندوق باشند.");
                break;
            default:
                throw new InvalidOperationException("کد عملیات انتقال معتبر نیست.");
        }

        // Balance control for cash outflows
        if (src.Type == TreasuryAccountType.Cash && !req.AllowNegativeCash)
        {
            var available = TreasuryBalanceHelper.GetAccountBalance(db, req.FiscalYearId, src.Id);
            if (req.Amount + req.BankFeeAmount > available + 0.01m)
                throw new InvalidOperationException($"موجودی صندوق «{src.Name}» ({PersianNumberHelper.FormatMoney(available)}) برای این انتقال کافی نیست.");
        }

        var feeAmount = req.OperationCode == PaymentOperationCodes.TransferBankToBank ? req.BankFeeAmount : 0m;
        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();
        var now = DateTime.UtcNow;
        var cleanRef = string.IsNullOrWhiteSpace(req.ReferenceNumber) ? null : BankHelper.NormalizeDigits(req.ReferenceNumber).Trim();
        var cleanAttach = string.IsNullOrWhiteSpace(req.AttachmentPath) ? null : req.AttachmentPath.Trim();
        var desc = string.IsNullOrWhiteSpace(req.Description)
            ? $"{opType.Title}: از {src.Name} به {dst.Name}"
            : req.Description.Trim();
        var groupId = Guid.NewGuid().ToString("N");

        int? cashierPartyId = req.CashierPartyId;
        string? cashierName = null;
        if (cashierPartyId.HasValue)
        {
            var p = db.Parties.FirstOrDefault(x => x.Id == cashierPartyId.Value)
                ?? throw new InvalidOperationException("صندوقدار انتخاب‌شده یافت نشد.");
            if (!p.IsActive)
                throw new InvalidOperationException($"طرف حساب / صندوقدار «{p.DisplayName}» غیرفعال است.");
            cashierName = p.DisplayName;
        }

        // Strictly asset-to-asset transfer (never creates fake revenue or expense; only optional real bank fee goes to 5210)
        var journal = new List<AccountingEngine.JournalLine>
        {
            new(dst.LedgerAccountId, req.Amount, 0m, $"{opType.Title} (ورودی به {dst.Name}): {desc}", PartyId: cashierPartyId),
            new(src.LedgerAccountId, 0m, req.Amount, $"{opType.Title} (خروجی از {src.Name}): {desc}", PartyId: cashierPartyId),
        };
        if (feeAmount > 0m)
        {
            var feeAcc = db.Accounts.FirstOrDefault(a => a.FiscalYearId == req.FiscalYearId && a.Code == "5210")
                ?? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "5200");
            journal.Add(new(feeAcc.Id, feeAmount, 0m, $"کارمزد بانکی {opType.Title} از {src.Name}"));
            journal.Add(new(src.LedgerAccountId, 0m, feeAmount, $"کسر کارمزد بانکی از {src.Name}"));
        }

        PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);

        var payNo = (db.Payments.Max(p => (int?)p.PaymentNumber) ?? 0) + 1;
        var recNo = (db.Receipts.Max(r => (int?)r.ReceiptNumber) ?? 0) + 1;
        var legacyType = req.OperationCode == PaymentOperationCodes.TransferBankToBank
            ? ReceiptPaymentType.BankTransfer
            : ReceiptPaymentType.Cash;

        var payment = new Payment
        {
            PaymentNumber = payNo,
            Date = req.Date,
            TreasuryAccountId = src.Id,
            CounterpartyTreasuryAccountId = dst.Id,
            Amount = req.Amount,
            BankFeeAmount = feeAmount,
            Type = legacyType,
            OperationTypeId = opType.Id,
            PartyId = cashierPartyId,
            Description = cashierName is not null ? $"{desc} (صندوقدار: {cashierName})" : desc,
            ReferenceNumber = cleanRef,
            AttachmentPath = cleanAttach,
            TransferGroupId = groupId,
            IdempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? null : req.IdempotencyKey.Trim(),
            CreatedBy = user,
            CreatedAt = now,
            FiscalYearId = req.FiscalYearId,
        };
        var receipt = new Receipt
        {
            ReceiptNumber = recNo,
            Date = req.Date,
            TreasuryAccountId = dst.Id,
            CounterpartyTreasuryAccountId = src.Id,
            Amount = req.Amount,
            Type = legacyType,
            OperationTypeId = opType.Id,
            PartyId = cashierPartyId,
            Description = cashierName is not null ? $"{desc} (صندوقدار: {cashierName})" : desc,
            ReferenceNumber = cleanRef,
            AttachmentPath = cleanAttach,
            TransferGroupId = groupId,
            CreatedBy = user,
            CreatedAt = now,
            FiscalYearId = req.FiscalYearId,
        };
        db.Payments.Add(payment);
        db.Receipts.Add(receipt);
        db.SaveChanges();

        var lineMethod = req.OperationCode == PaymentOperationCodes.TransferBankToBank
            ? VoucherMethodKind.BankTransfer
            : VoucherMethodKind.Cash;

        db.PaymentVoucherLines.Add(new PaymentVoucherLine
        {
            PaymentId = payment.Id,
            Method = lineMethod,
            Amount = req.Amount,
            TreasuryAccountId = src.Id,
            ReferenceNumber = cleanRef,
            TransferDate = req.Date,
            Description = $"خروجی انتقال به {dst.Name}",
        });
        db.ReceiptVoucherLines.Add(new ReceiptVoucherLine
        {
            ReceiptId = receipt.Id,
            Method = lineMethod,
            Amount = req.Amount,
            TreasuryAccountId = dst.Id,
            ReferenceNumber = cleanRef,
            SlipDate = req.Date,
            Description = $"ورودی انتقال از {src.Name}",
        });

        var docNo = PostingGuards.NextDocNumber(db, req.FiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNo, req.Date, $"{opType.Title} - از {src.Name} به {dst.Name}",
            req.FiscalYearId, journal, isAutomatic: true, "Transfer", payment.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        payment.AccountingDocumentId = doc.Id;
        receipt.AccountingDocumentId = doc.Id;

        BankTransaction? outBt = null;
        BankTransaction? inBt = null;

        if (src.Type == TreasuryAccountType.Bank)
        {
            var btType = req.OperationCode == PaymentOperationCodes.TransferBankToCash
                ? BankTransactionType.CashWithdrawal
                : BankTransactionType.TransferOut;
            outBt = new BankTransaction
            {
                TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                Date = req.Date,
                TreasuryAccountId = src.Id,
                CounterpartyTreasuryAccountId = dst.Id,
                Type = btType,
                Direction = BankTransactionDirection.Out,
                Amount = req.Amount + feeAmount,
                ReferenceNumber = cleanRef,
                Description = feeAmount > 0m ? $"{desc} (شامل کارمزد {feeAmount:N0})" : desc,
                PartyId = cashierPartyId,
                AttachmentPath = cleanAttach,
                AccountingDocumentId = doc.Id,
                PaymentId = payment.Id,
                FiscalYearId = req.FiscalYearId,
                CreatedBy = user,
                CreatedAt = now,
            };
            db.BankTransactions.Add(outBt);
            db.SaveChanges();
        }

        if (dst.Type == TreasuryAccountType.Bank)
        {
            var btType = req.OperationCode == PaymentOperationCodes.TransferCashToBank
                ? BankTransactionType.CashDeposit
                : BankTransactionType.TransferIn;
            inBt = new BankTransaction
            {
                TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                Date = req.Date,
                TreasuryAccountId = dst.Id,
                CounterpartyTreasuryAccountId = src.Id,
                Type = btType,
                Direction = BankTransactionDirection.In,
                Amount = req.Amount,
                ReferenceNumber = cleanRef,
                Description = desc,
                PartyId = cashierPartyId,
                AttachmentPath = cleanAttach,
                AccountingDocumentId = doc.Id,
                ReceiptId = receipt.Id,
                RelatedTransactionId = outBt?.Id,
                FiscalYearId = req.FiscalYearId,
                CreatedBy = user,
                CreatedAt = now,
            };
            db.BankTransactions.Add(inBt);
            db.SaveChanges();

            if (outBt is not null)
            {
                outBt.RelatedTransactionId = inBt.Id;
                db.SaveChanges();
            }
        }

        BankHelper.LogAudit(db, user, $"Transfer.{req.OperationCode}",
            $"ثبت {opType.Title}: {req.Amount:N0} از «{src.Name}» به «{dst.Name}» (کارمزد: {feeAmount:N0})");
        db.SaveChanges();

        return new TransferOperationResult(groupId, payment, receipt, doc);
    }

    public Payment Create(PaymentVoucherRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var payment = CreateCore(db, req, existingPayment: null);
        tx.Commit();
        return payment;
    }

    public Payment Update(int paymentId, PaymentVoucherRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var existing = db.Payments
            .Include(p => p.Lines)
            .Include(p => p.Allocations)
            .FirstOrDefault(p => p.Id == paymentId)
            ?? throw new InvalidOperationException("رسید پرداخت یافت نشد.");

        if (existing.IsCancelled)
            throw new InvalidOperationException("امکان ویرایش رسید پرداخت ابطال‌شده وجود ندارد.");
        if (!string.IsNullOrWhiteSpace(existing.TransferGroupId))
            throw new InvalidOperationException("این رسید پرداخت بخشی از یک عملیات انتقالی دوطرفه است و به‌صورت مستقل قابل ویرایش نیست. ابتدا کل انتقال را ابطال کنید.");

        PostingGuards.EnsureFiscalYearOpen(db, existing.FiscalYearId);
        ReversePaymentEffects(db, existing, req.Date, "اصلاح و جایگزینی با نسخه جدید رسید پرداخت", req.CreatedBy);

        db.PaymentVoucherLines.RemoveRange(existing.Lines);
        db.VoucherAllocations.RemoveRange(existing.Allocations);
        existing.Lines.Clear();
        existing.Allocations.Clear();
        db.SaveChanges();

        var updated = CreateCore(db, req, existingPayment: existing);
        tx.Commit();
        return updated;
    }

    private Payment CreateCore(NovinDbContext db, PaymentVoucherRequest req, Payment? existingPayment)
    {
        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);
        PaymentOperationTypeService.EnsureDefaultTypes(db);

        var opType = db.PaymentOperationTypes.Include(t => t.LedgerAccount)
            .FirstOrDefault(t => t.Id == req.OperationTypeId)
            ?? throw new InvalidOperationException("نوع پرداخت انتخاب‌شده یافت نشد.");
        if (!opType.IsActive)
            throw new InvalidOperationException($"نوع عملیات «{opType.Title}» غیرفعال است.");

        // Delegate transfer codes cleanly to atomic transfer workflow
        if (PaymentOperationCodes.IsTransferCode(opType.Code))
        {
            if (existingPayment is not null)
                throw new InvalidOperationException("عملیات انتقالی قابل ویرایش نیست.");
            if (!req.CounterpartyTreasuryAccountId.HasValue)
                throw new InvalidOperationException("برای عملیات انتقال، انتخاب حساب مقصد الزامی است.");
            var transferAmt = req.Lines?.Sum(l => l.Amount) ?? 0m;
            var res = ExecuteTransferCore(db, new TransferOperationRequest(
                req.FiscalYearId, req.Date, opType.Code,
                req.PrimaryTreasuryAccountId, req.CounterpartyTreasuryAccountId.Value,
                transferAmt, req.BankFeeAmount, req.PartyId,
                req.ReferenceNumber, req.Description, req.AttachmentPath,
                req.CreatedBy, req.IdempotencyKey, req.AllowNegativeCash));
            return res.OutgoingPayment;
        }

        if (opType.Category != PaymentOperationCategory.Payment)
            throw new InvalidOperationException($"نوع عملیات «{opType.Title}» متعلق به رسید پرداخت نیست.");

        if (existingPayment is null && !string.IsNullOrWhiteSpace(req.IdempotencyKey))
        {
            if (db.Payments.Any(p => p.IdempotencyKey == req.IdempotencyKey))
                throw new InvalidOperationException("این رسید پرداخت قبلاً ثبت شده است (جلوگیری از ثبت تکراری).");
        }

        var lines = req.Lines?.ToList() ?? new List<VoucherMethodLineInput>();
        if (lines.Count == 0 && req.DiscountAmount <= 0m)
            throw new InvalidOperationException("حداقل یک روش پرداخت (نقد، چک، حواله بانکی یا تخفیف) ثبت کنید.");
        foreach (var l in lines)
        {
            if (l.Amount <= 0m)
                throw new InvalidOperationException($"مبلغ ردیف {VoucherLabels.Method(l.Method)} باید بزرگ‌تر از صفر باشد.");
        }
        if (req.DiscountAmount < 0m)
            throw new InvalidOperationException("تخفیف دریافتی نمی‌تواند منفی باشد.");

        var discountFromLines = lines.Where(l => l.Method == VoucherMethodKind.Discount).Sum(l => l.Amount);
        var totalDiscount = req.DiscountAmount + discountFromLines;
        var netPayment = lines.Where(l => l.Method != VoucherMethodKind.Discount).Sum(l => l.Amount);
        var totalSettlement = netPayment + totalDiscount;
        if (totalSettlement <= 0m)
            throw new InvalidOperationException("مبلغ کل پرداخت باید بزرگ‌تر از صفر باشد.");

        var primaryAcc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.PrimaryTreasuryAccountId)
            ?? throw new InvalidOperationException("حساب صندوق/بانک انتخاب‌شده یافت نشد.");
        BankHelper.EnsureAccountActive(primaryAcc);

        if (opType.Code == PaymentOperationCodes.PaySupplier && !req.PartyId.HasValue && !req.SupplierId.HasValue)
            throw new InvalidOperationException("برای پرداخت به تأمین‌کننده، انتخاب تأمین‌کننده/طرف حساب الزامی است.");
        if (opType.Code == PaymentOperationCodes.PayCustomer && !req.PartyId.HasValue && !req.CustomerId.HasValue)
            throw new InvalidOperationException("برای پرداخت به مشتری، انتخاب مشتری/طرف حساب الزامی است.");

        int? partyId = null, customerId = null, supplierId = null;
        string partyName = "";
        int partyLedgerId = 0;
        if (req.PartyId.HasValue || req.CustomerId.HasValue || req.SupplierId.HasValue)
        {
            (partyId, customerId, supplierId, partyName, partyLedgerId) =
                TreasuryBalanceHelper.ResolveParty(db, req.FiscalYearId, req.PartyId, req.CustomerId, req.SupplierId, preferReceivable: false);
        }

        // Control available cash balance per cash box in Application layer
        if (!req.AllowNegativeCash)
        {
            var cashByBox = new Dictionary<int, decimal>();
            foreach (var l in lines.Where(x => x.Method == VoucherMethodKind.Cash))
            {
                var boxId = l.TreasuryAccountId ?? primaryAcc.Id;
                cashByBox[boxId] = cashByBox.GetValueOrDefault(boxId) + l.Amount;
            }
            foreach (var (boxId, needed) in cashByBox)
            {
                var box = db.TreasuryAccounts.FirstOrDefault(t => t.Id == boxId)
                    ?? throw new InvalidOperationException("صندوق انتخاب‌شده یافت نشد.");
                if (box.Type != TreasuryAccountType.Cash) continue;
                var avail = TreasuryBalanceHelper.GetAccountBalance(db, req.FiscalYearId, boxId);
                if (needed > avail + 0.01m)
                    throw new InvalidOperationException($"موجودی صندوق «{box.Name}» ({PersianNumberHelper.FormatMoney(avail)}) برای پرداخت مبلغ {PersianNumberHelper.FormatMoney(needed)} کافی نیست.");
            }
        }

        // Validate allocations against total settlement (net + discount)
        var allocations = req.Allocations?.Where(a => a.AllocatedAmount > 0m).ToList() ?? new List<VoucherAllocationInput>();
        if (allocations.Count > 0)
        {
            var allocSum = allocations.Sum(a => a.AllocatedAmount);
            if (!req.AllowOverSettlement && allocSum > totalSettlement + 0.01m)
                throw new InvalidOperationException("جمع مبلغ تخصیص‌داده‌شده به فاکتورها نمی‌تواند بیشتر از مبلغ کل پرداخت و تخفیف باشد.");

            foreach (var al in allocations)
            {
                if (al.TargetType == "PurchaseInvoice")
                {
                    var inv = db.PurchaseInvoices.Include(i => i.Lines).FirstOrDefault(i => i.Id == al.TargetId)
                        ?? throw new InvalidOperationException("فاکتور خرید انتخاب‌شده یافت نشد.");
                    var rem = inv.Total - TreasuryBalanceHelper.GetPurchaseInvoiceSettled(db, inv.Id, existingPayment?.Id);
                    if (!req.AllowOverSettlement && al.AllocatedAmount > rem + 0.01m)
                        throw new InvalidOperationException($"مبلغ تخصیص‌یافته به فاکتور خرید {inv.InvoiceNumber} بیشتر از مانده قابل تسویه ({PersianNumberHelper.FormatMoney(rem)}) است.");
                }
                else if (al.TargetType == "SalesReturn")
                {
                    var ret = db.SalesReturns.Include(r => r.Lines).FirstOrDefault(r => r.Id == al.TargetId)
                        ?? throw new InvalidOperationException("سند برگشت از فروش انتخاب‌شده یافت نشد.");
                    var rem = ret.Total - TreasuryBalanceHelper.GetSalesReturnSettled(db, ret.Id, existingPayment?.Id);
                    if (!req.AllowOverSettlement && al.AllocatedAmount > rem + 0.01m)
                        throw new InvalidOperationException($"مبلغ تخصیص‌یافته به برگشت از فروش {ret.ReturnNumber} بیشتر از مانده ({PersianNumberHelper.FormatMoney(rem)}) است.");
                }
            }
        }

        int debitAccountId;
        if (opType.Code == PaymentOperationCodes.PaySupplier || opType.Code == PaymentOperationCodes.PayCustomer)
        {
            debitAccountId = partyLedgerId > 0
                ? partyLedgerId
                : (opType.LedgerAccountId ?? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "2111").Id);
        }
        else
        {
            debitAccountId = opType.LedgerAccountId
                ?? (partyLedgerId > 0 ? partyLedgerId : db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "5200").Id);
        }

        var now = DateTime.UtcNow;
        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();
        var desc = string.IsNullOrWhiteSpace(req.Description)
            ? (string.IsNullOrWhiteSpace(partyName) ? opType.Title : $"{opType.Title} - {partyName}")
            : req.Description.Trim();

        Payment payment;
        if (existingPayment is null)
        {
            var nextNo = (db.Payments.Max(p => (int?)p.PaymentNumber) ?? 0) + 1;
            payment = new Payment
            {
                PaymentNumber = nextNo,
                CreatedBy = user,
                CreatedAt = now,
            };
            db.Payments.Add(payment);
        }
        else
        {
            payment = existingPayment;
        }

        payment.Date = req.Date;
        payment.TreasuryAccountId = primaryAcc.Id;
        payment.Amount = netPayment;
        payment.DiscountAmount = totalDiscount;
        payment.BankFeeAmount = req.BankFeeAmount;
        payment.Type = VoucherLabels.ToLegacyType(lines.Select(l => l.Method));
        payment.Description = desc;
        payment.SupplierId = supplierId;
        payment.CustomerId = customerId;
        payment.PartyId = partyId;
        payment.OperationTypeId = opType.Id;
        payment.PurchaseInvoiceId = allocations.Count == 1 && allocations[0].TargetType == "PurchaseInvoice" ? allocations[0].TargetId : null;
        payment.SalesReturnId = allocations.Count == 1 && allocations[0].TargetType == "SalesReturn" ? allocations[0].TargetId : null;
        payment.ReferenceNumber = string.IsNullOrWhiteSpace(req.ReferenceNumber) ? null : BankHelper.NormalizeDigits(req.ReferenceNumber).Trim();
        payment.AttachmentPath = string.IsNullOrWhiteSpace(req.AttachmentPath) ? null : req.AttachmentPath.Trim();
        payment.IdempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? null : req.IdempotencyKey.Trim();
        payment.IsCancelled = false;
        payment.CancelledAt = null;
        payment.CancelReason = null;
        payment.FiscalYearId = req.FiscalYearId;

        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(debitAccountId, totalSettlement, 0m, desc,
                CustomerId: customerId, SupplierId: supplierId, PartyId: partyId),
        };

        var createdBankTxns = new List<BankTransaction>();
        var checksToAttach = new List<(Check Check, bool WasCreated)>();

        foreach (var line in lines)
        {
            var lineDesc = string.IsNullOrWhiteSpace(line.Description) ? desc : line.Description.Trim();
            var lineRef = string.IsNullOrWhiteSpace(line.ReferenceNumber) ? null : BankHelper.NormalizeDigits(line.ReferenceNumber).Trim();

            switch (line.Method)
            {
                case VoucherMethodKind.Cash:
                {
                    var cashAcc = line.TreasuryAccountId.HasValue
                        ? db.TreasuryAccounts.FirstOrDefault(t => t.Id == line.TreasuryAccountId.Value)
                        : primaryAcc;
                    if (cashAcc is null || cashAcc.Type != TreasuryAccountType.Cash)
                        throw new InvalidOperationException("برای پرداخت نقدی، انتخاب یک صندوق معتبر و فعال الزامی است.");
                    BankHelper.EnsureAccountActive(cashAcc);

                    journal.Add(new(cashAcc.LedgerAccountId, 0m, line.Amount, $"پرداخت نقدی - رسید پرداخت {payment.PaymentNumber}: {lineDesc}"));
                    db.PaymentVoucherLines.Add(new PaymentVoucherLine
                    {
                        PaymentId = payment.Id,
                        Method = VoucherMethodKind.Cash,
                        Amount = line.Amount,
                        TreasuryAccountId = cashAcc.Id,
                        ReferenceNumber = lineRef,
                        Description = lineDesc,
                    });
                    break;
                }
                case VoucherMethodKind.Check:
                {
                    if (line.IsEndorsedCheck && line.ExistingCheckId.HasValue)
                    {
                        var chk = db.Checks.FirstOrDefault(c => c.Id == line.ExistingCheckId.Value)
                            ?? throw new InvalidOperationException("چک انتخاب‌شده برای خرج کردن یافت نشد.");
                        if (chk.Type != CheckType.Received || chk.Status != CheckStatus.InHand)
                            throw new InvalidOperationException("فقط چک دریافتیِ در دسترس (نزد صندوق) قابل خرج کردن است.");
                        if (Math.Abs(chk.Amount - line.Amount) > 0.01m)
                            throw new InvalidOperationException("مبلغ ردیف با مبلغ چک انتخاب‌شده برابر نیست.");

                        var from = chk.Status;
                        chk.Status = CheckStatus.PassedToSupplier;
                        if (supplierId.HasValue) chk.SupplierId = supplierId.Value;
                        chk.PaymentId = payment.Id;

                        var notesReceivable = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "1211");
                        journal.Add(new(notesReceivable.Id, 0m, chk.Amount,
                            $"خرج چک دریافتی {chk.CheckNumber} - رسید پرداخت {payment.PaymentNumber}",
                            CustomerId: chk.CustomerId, SupplierId: supplierId, PartyId: partyId));

                        BankHelper.RecordCheckStatusHistory(db, chk.Id, req.Date, from, CheckStatus.PassedToSupplier, null, null,
                            $"خرج چک {chk.CheckNumber} به «{partyName}» در رسید پرداخت {payment.PaymentNumber}", user);

                        db.PaymentVoucherLines.Add(new PaymentVoucherLine
                        {
                            PaymentId = payment.Id,
                            Method = VoucherMethodKind.Check,
                            Amount = chk.Amount,
                            CheckId = chk.Id,
                            IsEndorsedCheck = true,
                            ReferenceNumber = chk.CheckNumber,
                            BankName = chk.BankName,
                            DueDate = chk.DueDate,
                            Description = $"خرج چک {chk.CheckNumber} - {lineDesc}",
                        });
                    }
                    else if (line.ExistingCheckId.HasValue)
                    {
                        var chk = db.Checks.FirstOrDefault(c => c.Id == line.ExistingCheckId.Value)
                            ?? throw new InvalidOperationException("چک پرداختنی انتخاب‌شده یافت نشد.");
                        if (chk.Type != CheckType.Payable || chk.Status != CheckStatus.InHand)
                            throw new InvalidOperationException("چک پرداختنی انتخاب‌شده در وضعیت مجاز نیست.");
                        if (Math.Abs(chk.Amount - line.Amount) > 0.01m)
                            throw new InvalidOperationException("مبلغ ردیف با مبلغ چک انتخاب‌شده برابر نیست.");

                        chk.PaymentId = payment.Id;
                        var notesPayable = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "2113");
                        journal.Add(new(notesPayable.Id, 0m, chk.Amount,
                            $"چک پرداختنی {chk.CheckNumber} - رسید پرداخت {payment.PaymentNumber}",
                            SupplierId: supplierId, CustomerId: customerId, PartyId: partyId));

                        db.PaymentVoucherLines.Add(new PaymentVoucherLine
                        {
                            PaymentId = payment.Id,
                            Method = VoucherMethodKind.Check,
                            Amount = chk.Amount,
                            CheckId = chk.Id,
                            IsEndorsedCheck = false,
                            TreasuryAccountId = chk.TreasuryAccountId,
                            ReferenceNumber = chk.CheckNumber,
                            BankName = chk.BankName,
                            DueDate = chk.DueDate,
                            Description = lineDesc,
                        });
                    }
                    else
                    {
                        var chkNo = BankHelper.NormalizeDigits(line.CheckNumber ?? "").Trim();
                        if (string.IsNullOrWhiteSpace(chkNo))
                            throw new InvalidOperationException("شماره چک پرداختنی الزامی است.");
                        var bankAcc = line.TreasuryAccountId.HasValue
                            ? db.TreasuryAccounts.FirstOrDefault(t => t.Id == line.TreasuryAccountId.Value)
                            : (primaryAcc.Type == TreasuryAccountType.Bank ? primaryAcc : null);
                        if (bankAcc is not null) BankHelper.EnsureAccountActive(bankAcc);

                        var dueDate = line.DueDate ?? req.Date;
                        var check = new Check
                        {
                            Type = CheckType.Payable,
                            Status = CheckStatus.InHand,
                            CheckNumber = chkNo,
                            BankName = string.IsNullOrWhiteSpace(line.BankName) ? (bankAcc?.BankName ?? bankAcc?.Name) : line.BankName.Trim(),
                            Amount = line.Amount,
                            IssueDate = req.Date,
                            DueDate = dueDate,
                            SupplierId = supplierId,
                            CustomerId = customerId,
                            TreasuryAccountId = bankAcc?.Id,
                            PaymentId = payment.Id,
                            Description = string.Join(" | ", new[]
                            {
                                string.IsNullOrWhiteSpace(line.BranchName) ? null : $"شعبه: {line.BranchName.Trim()}",
                                string.IsNullOrWhiteSpace(line.AccountHolderName) ? null : $"صاحب حساب: {line.AccountHolderName.Trim()}",
                                lineDesc
                            }.Where(s => !string.IsNullOrWhiteSpace(s))),
                            FiscalYearId = req.FiscalYearId,
                        };
                        db.Checks.Add(check);
                        db.SaveChanges();
                        checksToAttach.Add((check, true));

                        var notesPayable = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "2113");
                        journal.Add(new(notesPayable.Id, 0m, check.Amount,
                            $"صدور چک پرداختنی {check.CheckNumber} - رسید پرداخت {payment.PaymentNumber}",
                            SupplierId: supplierId, CustomerId: customerId, PartyId: partyId));

                        db.PaymentVoucherLines.Add(new PaymentVoucherLine
                        {
                            PaymentId = payment.Id,
                            Method = VoucherMethodKind.Check,
                            Amount = check.Amount,
                            TreasuryAccountId = bankAcc?.Id,
                            CheckId = check.Id,
                            IsEndorsedCheck = false,
                            ReferenceNumber = check.CheckNumber,
                            BankName = check.BankName,
                            BranchName = line.BranchName,
                            AccountHolderName = line.AccountHolderName,
                            DueDate = check.DueDate,
                            Description = lineDesc,
                        });
                    }
                    break;
                }
                case VoucherMethodKind.BankTransfer:
                case VoucherMethodKind.DepositSlip:
                {
                    var bankAcc = line.TreasuryAccountId.HasValue
                        ? db.TreasuryAccounts.FirstOrDefault(t => t.Id == line.TreasuryAccountId.Value)
                        : primaryAcc;
                    if (bankAcc is null || bankAcc.Type != TreasuryAccountType.Bank)
                        throw new InvalidOperationException("برای حواله بانکی، انتخاب حساب بانکی مبدأ معتبر الزامی است.");
                    BankHelper.EnsureAccountActive(bankAcc);

                    journal.Add(new(bankAcc.LedgerAccountId, 0m, line.Amount,
                        $"حواله بانکی از {bankAcc.Name} - رسید پرداخت {payment.PaymentNumber}: {lineDesc}"));

                    var bt = new BankTransaction
                    {
                        TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                        Date = line.TransferDate ?? req.Date,
                        TreasuryAccountId = bankAcc.Id,
                        Type = partyId.HasValue || supplierId.HasValue || customerId.HasValue
                            ? BankTransactionType.PartyPayment
                            : BankTransactionType.Payment,
                        Direction = BankTransactionDirection.Out,
                        Amount = line.Amount,
                        ReferenceNumber = lineRef,
                        Description = $"حواله بانکی — رسید پرداخت {payment.PaymentNumber}: {lineDesc}",
                        PartyId = partyId,
                        SupplierId = supplierId,
                        CustomerId = customerId,
                        PaymentId = payment.Id,
                        AttachmentPath = payment.AttachmentPath,
                        FiscalYearId = req.FiscalYearId,
                        CreatedBy = user,
                        CreatedAt = now,
                    };
                    db.BankTransactions.Add(bt);
                    createdBankTxns.Add(bt);

                    db.PaymentVoucherLines.Add(new PaymentVoucherLine
                    {
                        PaymentId = payment.Id,
                        Method = VoucherMethodKind.BankTransfer,
                        Amount = line.Amount,
                        TreasuryAccountId = bankAcc.Id,
                        ReferenceNumber = lineRef,
                        TransferDate = line.TransferDate ?? req.Date,
                        Description = lineDesc,
                    });
                    break;
                }
                case VoucherMethodKind.Discount:
                {
                    // Handled via totalDiscount below to avoid double posting
                    db.PaymentVoucherLines.Add(new PaymentVoucherLine
                    {
                        PaymentId = payment.Id,
                        Method = VoucherMethodKind.Discount,
                        Amount = line.Amount,
                        Description = lineDesc,
                    });
                    break;
                }
                default:
                    throw new InvalidOperationException($"روش پرداخت «{VoucherLabels.Method(line.Method)}» پشتیبانی نمی‌شود.");
            }
        }

        if (totalDiscount > 0m)
        {
            var discountAcc = db.Accounts.FirstOrDefault(a => a.FiscalYearId == req.FiscalYearId && a.Code == "4210")
                ?? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "4200");
            journal.Add(new(discountAcc.Id, 0m, totalDiscount, $"تخفیف دریافتی - رسید پرداخت {payment.PaymentNumber}",
                SupplierId: supplierId, CustomerId: customerId, PartyId: partyId));
        }

        PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
        var docNo = PostingGuards.NextDocNumber(db, req.FiscalYearId);
        var doc = new AccountingEngine().CreateDocument(
            docNo, req.Date, $"رسید پرداخت {payment.PaymentNumber} - {desc}",
            req.FiscalYearId, journal, isAutomatic: true, "Payment", payment.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        payment.AccountingDocumentId = doc.Id;
        foreach (var bt in createdBankTxns)
            bt.AccountingDocumentId = doc.Id;
        foreach (var (chk, wasCreated) in checksToAttach)
        {
            if (wasCreated)
                BankHelper.RecordCheckStatusHistory(db, chk.Id, req.Date, null, CheckStatus.InHand, chk.TreasuryAccountId, doc.Id,
                    $"صدور چک پرداختنی {chk.CheckNumber} در رسید پرداخت {payment.PaymentNumber}", user);
        }

        foreach (var al in allocations)
        {
            db.VoucherAllocations.Add(new VoucherAllocation
            {
                PaymentId = payment.Id,
                PurchaseInvoiceId = al.TargetType == "PurchaseInvoice" ? al.TargetId : null,
                SalesReturnId = al.TargetType == "SalesReturn" ? al.TargetId : null,
                AllocatedAmount = al.AllocatedAmount,
                Description = al.Description,
            });
        }

        BankHelper.LogAudit(db, user, existingPayment is null ? "PaymentVoucher.Create" : "PaymentVoucher.Update",
            $"ثبت رسید پرداخت {payment.PaymentNumber} ({opType.Title}) خالص {netPayment:N0} / تخفیف {totalDiscount:N0}");
        db.SaveChanges();
        return payment;
    }

    public AccountingDocument Cancel(int paymentId, DateTime cancelDate, string reason, string? username = null)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var payment = db.Payments.Include(p => p.Lines).FirstOrDefault(p => p.Id == paymentId)
            ?? throw new InvalidOperationException("رسید پرداخت یافت نشد.");
        if (payment.IsCancelled)
            throw new InvalidOperationException("این رسید پرداخت قبلاً ابطال شده است.");
        PostingGuards.EnsureFiscalYearOpen(db, payment.FiscalYearId);

        AccountingDocument reversal;
        if (!string.IsNullOrWhiteSpace(payment.TransferGroupId))
        {
            reversal = CancelTransferGroupCore(db, payment.TransferGroupId, cancelDate, reason, username);
        }
        else
        {
            reversal = ReversePaymentEffects(db, payment, cancelDate, reason, username);
        }

        tx.Commit();
        return reversal;
    }

    internal static AccountingDocument CancelTransferGroupCore(
        NovinDbContext db, string transferGroupId, DateTime cancelDate, string reason, string? username)
    {
        var payments = db.Payments.Where(p => p.TransferGroupId == transferGroupId).ToList();
        var receipts = db.Receipts.Where(r => r.TransferGroupId == transferGroupId).ToList();

        if (payments.All(p => p.IsCancelled) && receipts.All(r => r.IsCancelled))
            throw new InvalidOperationException("این عملیات انتقالی قبلاً ابطال شده است.");

        var docId = payments.FirstOrDefault(p => p.AccountingDocumentId.HasValue)?.AccountingDocumentId
            ?? receipts.FirstOrDefault(r => r.AccountingDocumentId.HasValue)?.AccountingDocumentId
            ?? throw new InvalidOperationException("سند حسابداری متصل به این انتقال یافت نشد.");

        var original = db.Documents.Include(d => d.Lines).First(d => d.Id == docId);
        var fiscalYearId = original.FiscalYearId;
        PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);

        var revNo = PostingGuards.NextDocNumber(db, fiscalYearId);
        var reversal = new AccountingEngine().CreateReversal(original, revNo, cancelDate);
        original.Status = DocumentStatus.Reversed;
        db.Documents.Add(reversal);
        db.SaveChanges();

        var now = DateTime.UtcNow;
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال کامل عملیات انتقالی" : reason.Trim();

        foreach (var p in payments)
        {
            p.IsCancelled = true;
            p.CancelledAt = now;
            p.CancelReason = cleanReason;
            var bts = db.BankTransactions.Where(t => t.PaymentId == p.Id && !t.IsCancelled).ToList();
            foreach (var bt in bts)
            {
                bt.IsCancelled = true;
                bt.CancelledAt = now;
                bt.CancelReason = cleanReason;
            }
        }
        foreach (var r in receipts)
        {
            r.IsCancelled = true;
            r.CancelledAt = now;
            r.CancelReason = cleanReason;
            var bts = db.BankTransactions.Where(t => t.ReceiptId == r.Id && !t.IsCancelled).ToList();
            foreach (var bt in bts)
            {
                bt.IsCancelled = true;
                bt.CancelledAt = now;
                bt.CancelReason = cleanReason;
            }
        }

        BankHelper.LogAudit(db, username, "Transfer.Cancel",
            $"ابطال کامل عملیات انتقالی (گروه {transferGroupId[..8]}) و صدور سند برگشتی {revNo} — {cleanReason}");
        db.SaveChanges();
        return reversal;
    }

    internal static AccountingDocument ReversePaymentEffects(
        NovinDbContext db, Payment payment, DateTime cancelDate, string reason, string? username)
    {
        var docId = payment.AccountingDocumentId
            ?? db.Documents.Where(d => d.ReferenceType == "Payment" && d.ReferenceId == payment.Id && d.ReversalOfDocumentId == null)
                .OrderByDescending(d => d.Id).Select(d => (int?)d.Id).FirstOrDefault();

        if (!docId.HasValue)
            throw new InvalidOperationException("سند حسابداری مرتبط با این پرداخت یافت نشد.");

        var original = db.Documents.Include(d => d.Lines).First(d => d.Id == docId.Value);
        var revNo = PostingGuards.NextDocNumber(db, payment.FiscalYearId);
        var reversal = new AccountingEngine().CreateReversal(original, revNo, cancelDate);
        original.Status = DocumentStatus.Reversed;
        db.Documents.Add(reversal);
        db.SaveChanges();

        var now = DateTime.UtcNow;
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال دستی توسط کاربر" : reason.Trim();
        payment.IsCancelled = true;
        payment.CancelledAt = now;
        payment.CancelReason = cleanReason;

        var bts = db.BankTransactions.Where(t => t.PaymentId == payment.Id && !t.IsCancelled).ToList();
        foreach (var bt in bts)
        {
            bt.IsCancelled = true;
            bt.CancelledAt = now;
            bt.CancelReason = cleanReason;
        }

        foreach (var line in payment.Lines.Where(l => l.CheckId.HasValue))
        {
            var chk = db.Checks.FirstOrDefault(c => c.Id == line.CheckId!.Value);
            if (chk is null) continue;
            if (line.IsEndorsedCheck && chk.Status == CheckStatus.PassedToSupplier && chk.PaymentId == payment.Id)
            {
                chk.Status = CheckStatus.InHand;
                chk.SupplierId = null;
                chk.PaymentId = null;
                BankHelper.RecordCheckStatusHistory(db, chk.Id, cancelDate, CheckStatus.PassedToSupplier, CheckStatus.InHand, null, reversal.Id,
                    $"برگشت چک خرج‌شده {chk.CheckNumber} به صندوق در اثر ابطال رسید پرداخت {payment.PaymentNumber}", username);
            }
            else if (!line.IsEndorsedCheck && chk.Type == CheckType.Payable && chk.Status == CheckStatus.InHand && chk.PaymentId == payment.Id)
            {
                chk.Status = CheckStatus.Cancelled;
                BankHelper.RecordCheckStatusHistory(db, chk.Id, cancelDate, CheckStatus.InHand, CheckStatus.Cancelled, chk.TreasuryAccountId, reversal.Id,
                    $"ابطال چک پرداختنی {chk.CheckNumber} در اثر ابطال رسید پرداخت {payment.PaymentNumber}", username);
            }
        }

        BankHelper.LogAudit(db, username, "PaymentVoucher.Cancel",
            $"ابطال رسید پرداخت {payment.PaymentNumber} و صدور سند معکوس {revNo} — {cleanReason}");
        db.SaveChanges();
        return reversal;
    }

    public List<PaymentVoucherListRow> GetAll(int fiscalYearId, VoucherFilter? filter = null)
    {
        using var db = new NovinDbContext(_dbPath);
        PaymentOperationTypeService.EnsureDefaultTypes(db);

        var q = db.Payments
            .Include(p => p.TreasuryAccount)
            .Include(p => p.OperationType)
            .Include(p => p.Party)
            .Include(p => p.Supplier)
            .Include(p => p.Customer)
            .Include(p => p.Lines)
            .Include(p => p.Allocations)
            .Where(p => p.FiscalYearId == fiscalYearId);

        if (filter is not null)
        {
            if (filter.From.HasValue) q = q.Where(p => p.Date >= filter.From.Value.Date);
            if (filter.To.HasValue) q = q.Where(p => p.Date <= filter.To.Value.Date.AddDays(1).AddTicks(-1));
            if (filter.OperationTypeId.HasValue) q = q.Where(p => p.OperationTypeId == filter.OperationTypeId.Value);
            if (filter.TreasuryAccountId.HasValue)
                q = q.Where(p => p.TreasuryAccountId == filter.TreasuryAccountId.Value
                                 || p.CounterpartyTreasuryAccountId == filter.TreasuryAccountId.Value
                                 || p.Lines.Any(l => l.TreasuryAccountId == filter.TreasuryAccountId.Value));
            if (filter.IsCancelled.HasValue) q = q.Where(p => p.IsCancelled == filter.IsCancelled.Value);
        }

        var payments = q.OrderByDescending(p => p.Date).ThenByDescending(p => p.PaymentNumber).ToList();
        var docIds = payments.Where(p => p.AccountingDocumentId.HasValue).Select(p => p.AccountingDocumentId!.Value).Distinct().ToList();
        var docNums = db.Documents.Where(d => docIds.Contains(d.Id)).ToDictionary(d => d.Id, d => d.DocumentNumber);

        var legacyDocs = db.Documents
            .Where(d => d.FiscalYearId == fiscalYearId && d.ReferenceType == "Payment" && d.ReferenceId != null && d.ReversalOfDocumentId == null)
            .Select(d => new { RefId = d.ReferenceId!.Value, d.DocumentNumber })
            .ToList()
            .GroupBy(x => x.RefId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.DocumentNumber).Last().DocumentNumber);

        var rows = new List<PaymentVoucherListRow>();
        foreach (var p in payments)
        {
            if (filter?.Method.HasValue == true)
            {
                var hasMethod = p.Lines.Count > 0
                    ? p.Lines.Any(l => l.Method == filter.Method.Value)
                    : ReceiptVoucherService.MapLegacyMethod(p.Type) == filter.Method.Value;
                if (!hasMethod) continue;
            }

            var methodsList = p.Lines.Count > 0
                ? p.Lines.Select(l => VoucherLabels.Method(l.Method)).Distinct().ToList()
                : new List<string> { VoucherLabels.LegacyType(p.Type) };
            if (p.DiscountAmount > 0m && !methodsList.Contains(VoucherLabels.Method(VoucherMethodKind.Discount)))
                methodsList.Add(VoucherLabels.Method(VoucherMethodKind.Discount));

            var partyName = p.Party?.DisplayName ?? p.Supplier?.Name ?? p.Customer?.Name ?? "—";
            var opTitle = p.OperationType?.Title ?? (p.SupplierId.HasValue ? "پرداخت به تأمین‌کننده" : p.CustomerId.HasValue ? "پرداخت به مشتری" : "پرداخت عمومی");
            var opCode = p.OperationType?.Code ?? "";
            int? docNum = p.AccountingDocumentId.HasValue && docNums.TryGetValue(p.AccountingDocumentId.Value, out var dn)
                ? dn
                : (legacyDocs.TryGetValue(p.Id, out var ldn) ? ldn : (int?)null);

            rows.Add(new PaymentVoucherListRow(
                p, opTitle, opCode, partyName, p.TreasuryAccount?.Name ?? "—",
                string.Join("، ", methodsList), VoucherLabels.Status(p.IsCancelled), docNum,
                p.Allocations.Count + (p.PurchaseInvoiceId.HasValue && p.Allocations.Count == 0 ? 1 : 0),
                !string.IsNullOrWhiteSpace(p.TransferGroupId)));
        }

        if (!string.IsNullOrWhiteSpace(filter?.Search))
        {
            var s = BankHelper.NormalizeDigits(filter.Search).Trim();
            rows = rows.Where(x =>
                x.Payment.PaymentNumber.ToString().Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.PartyName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.AccountName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.OperationTypeTitle.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.Payment.Description.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (x.Payment.ReferenceNumber?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false)
                || VoucherLabels.FormatJalali(x.Payment.Date).Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return rows;
    }

    public PaymentVoucherDetails GetDetails(int paymentId)
    {
        using var db = new NovinDbContext(_dbPath);
        var p = db.Payments
            .Include(x => x.TreasuryAccount)
            .Include(x => x.OperationType)
            .Include(x => x.Party)
            .Include(x => x.Supplier)
            .Include(x => x.Customer)
            .Include(x => x.Lines)
            .Include(x => x.Allocations)
            .FirstOrDefault(x => x.Id == paymentId)
            ?? throw new InvalidOperationException("رسید پرداخت یافت نشد.");

        var docNum = p.AccountingDocumentId.HasValue
            ? db.Documents.Where(d => d.Id == p.AccountingDocumentId.Value).Select(d => (int?)d.DocumentNumber).FirstOrDefault()
            : db.Documents.Where(d => d.ReferenceType == "Payment" && d.ReferenceId == p.Id && d.ReversalOfDocumentId == null)
                .OrderByDescending(d => d.Id).Select(d => (int?)d.DocumentNumber).FirstOrDefault();

        var accNames = db.TreasuryAccounts.ToDictionary(t => t.Id, t => t.Name);
        var cpName = p.CounterpartyTreasuryAccountId.HasValue && accNames.TryGetValue(p.CounterpartyTreasuryAccountId.Value, out var cn) ? cn : null;
        var checkIds = p.Lines.Where(l => l.CheckId.HasValue).Select(l => l.CheckId!.Value).Distinct().ToList();
        var checks = db.Checks.Where(c => checkIds.Contains(c.Id)).ToDictionary(c => c.Id);

        var allocRows = new List<VoucherAllocationDisplayRow>();
        foreach (var al in p.Allocations)
        {
            if (al.PurchaseInvoiceId.HasValue)
            {
                var inv = db.PurchaseInvoices.FirstOrDefault(i => i.Id == al.PurchaseInvoiceId.Value);
                if (inv is not null)
                    allocRows.Add(new("PurchaseInvoice", inv.Id, inv.InvoiceNumber, inv.Date, al.AllocatedAmount, $"فاکتور خرید {inv.InvoiceNumber}", al.Description));
            }
            else if (al.SalesReturnId.HasValue)
            {
                var ret = db.SalesReturns.FirstOrDefault(x => x.Id == al.SalesReturnId.Value);
                if (ret is not null)
                    allocRows.Add(new("SalesReturn", ret.Id, ret.ReturnNumber, ret.Date, al.AllocatedAmount, $"برگشت از فروش {ret.ReturnNumber}", al.Description));
            }
        }
        if (allocRows.Count == 0 && p.PurchaseInvoiceId.HasValue)
        {
            var inv = db.PurchaseInvoices.FirstOrDefault(i => i.Id == p.PurchaseInvoiceId.Value);
            if (inv is not null)
                allocRows.Add(new("PurchaseInvoice", inv.Id, inv.InvoiceNumber, inv.Date, p.Amount, $"فاکتور خرید {inv.InvoiceNumber}", "تسویه مستقیم فاکتور"));
        }

        var partyName = p.Party?.DisplayName ?? p.Supplier?.Name ?? p.Customer?.Name ?? "—";
        var opTitle = p.OperationType?.Title ?? "پرداخت عمومی";
        var opCode = p.OperationType?.Code ?? "";

        return new PaymentVoucherDetails(p, opTitle, opCode, partyName, p.TreasuryAccount?.Name ?? "—",
            cpName, docNum, p.Lines, allocRows, accNames, checks);
    }
}

/// <summary>
/// Implements all 11 Dasht receipt/payment reports using real accounting/voucher data.
/// </summary>
public class TreasuryVoucherReportService
{
    private readonly string _dbPath;
    public TreasuryVoucherReportService(string dbPath) => _dbPath = dbPath;

    public sealed record GenericReportResult(
        string Title,
        List<string> Headers,
        List<List<object?>> Rows,
        string SummaryText);

    // 1. دریافت روزانه
    public GenericReportResult GetDailyReceipts(int fiscalYearId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Receipts.Include(r => r.OperationType).Include(r => r.Party).Include(r => r.Customer).Include(r => r.Supplier).Include(r => r.TreasuryAccount)
            .Where(r => r.FiscalYearId == fiscalYearId && !r.IsCancelled);
        if (from.HasValue) q = q.Where(r => r.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(r => r.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        var list = q.OrderBy(r => r.Date).ThenBy(r => r.ReceiptNumber).ToList();

        var headers = new List<string> { "شماره رسید", "تاریخ", "نوع دریافت", "طرف حساب", "حساب مقصد", "مبلغ (ریال)", "شرح" };
        var rows = list.Select(r => new List<object?>
        {
            r.ReceiptNumber, VoucherLabels.FormatJalali(r.Date),
            r.OperationType?.Title ?? "دریافت عمومی",
            r.Party?.DisplayName ?? r.Customer?.Name ?? r.Supplier?.Name ?? "—",
            r.TreasuryAccount?.Name ?? "—", r.Amount, r.Description
        }).ToList();
        return new("گزارش دریافت روزانه", headers, rows,
            $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع کل: {PersianNumberHelper.FormatMoneyRial(list.Sum(x => x.Amount))}");
    }

    // 2. پرداخت روزانه
    public GenericReportResult GetDailyPayments(int fiscalYearId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Payments.Include(p => p.OperationType).Include(p => p.Party).Include(p => p.Supplier).Include(p => p.Customer).Include(p => p.TreasuryAccount)
            .Where(p => p.FiscalYearId == fiscalYearId && !p.IsCancelled);
        if (from.HasValue) q = q.Where(p => p.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(p => p.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        var list = q.OrderBy(p => p.Date).ThenBy(p => p.PaymentNumber).ToList();

        var headers = new List<string> { "شماره رسید", "تاریخ", "نوع پرداخت", "طرف حساب", "حساب مبدأ", "مبلغ خالص", "تخفیف دریافتی", "کارمزد", "شرح" };
        var rows = list.Select(p => new List<object?>
        {
            p.PaymentNumber, VoucherLabels.FormatJalali(p.Date),
            p.OperationType?.Title ?? "پرداخت عمومی",
            p.Party?.DisplayName ?? p.Supplier?.Name ?? p.Customer?.Name ?? "—",
            p.TreasuryAccount?.Name ?? "—", p.Amount, p.DiscountAmount, p.BankFeeAmount, p.Description
        }).ToList();
        return new("گزارش پرداخت روزانه", headers, rows,
            $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع خالص: {PersianNumberHelper.FormatMoneyRial(list.Sum(x => x.Amount))} | جمع تخفیف: {PersianNumberHelper.FormatMoneyRial(list.Sum(x => x.DiscountAmount))}");
    }

    // 3. گردش صندوق
    public GenericReportResult GetCashBoxTurnover(int fiscalYearId, int? treasuryAccountId, DateTime? from, DateTime? to) =>
        GetTreasuryTurnoverCore(fiscalYearId, TreasuryAccountType.Cash, treasuryAccountId, from, to, "گزارش گردش صندوق");

    // 4. گردش بانک
    public GenericReportResult GetBankTurnover(int fiscalYearId, int? treasuryAccountId, DateTime? from, DateTime? to) =>
        GetTreasuryTurnoverCore(fiscalYearId, TreasuryAccountType.Bank, treasuryAccountId, from, to, "گزارش گردش بانک");

    private GenericReportResult GetTreasuryTurnoverCore(
        int fiscalYearId, TreasuryAccountType accType, int? treasuryAccountId, DateTime? from, DateTime? to, string title)
    {
        using var db = new NovinDbContext(_dbPath);
        var accounts = db.TreasuryAccounts.Include(t => t.LedgerAccount)
            .Where(t => t.Type == accType && (!treasuryAccountId.HasValue || t.Id == treasuryAccountId.Value))
            .ToList();
        var ledgerIds = accounts.Select(a => a.LedgerAccountId).Distinct().ToList();
        var nameByLedger = accounts.GroupBy(a => a.LedgerAccountId).ToDictionary(g => g.Key, g => g.First().Name);

        var q = db.DocumentLines.Include(l => l.Document)
            .Where(l => ledgerIds.Contains(l.AccountId)
                        && l.Document!.FiscalYearId == fiscalYearId
                        && (l.Document!.Status == DocumentStatus.Posted || l.Document!.Status == DocumentStatus.Reversed));
        if (from.HasValue) q = q.Where(l => l.Document!.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(l => l.Document!.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        var lines = q.OrderBy(l => l.Document!.Date).ThenBy(l => l.Document!.DocumentNumber).ThenBy(l => l.Id).ToList();

        decimal running = accounts.Sum(a => a.LedgerAccount.OpeningDebit - a.LedgerAccount.OpeningCredit);
        var headers = new List<string> { "تاریخ", "شماره سند", "حساب", "شرح", "ورودی / بدهکار", "خروجی / بستانکار", "مانده" };
        var rows = new List<List<object?>>();
        foreach (var l in lines)
        {
            running += l.Debit - l.Credit;
            rows.Add(new List<object?>
            {
                VoucherLabels.FormatJalali(l.Document!.Date), l.Document.DocumentNumber,
                nameByLedger.GetValueOrDefault(l.AccountId, "—"),
                string.IsNullOrWhiteSpace(l.Description) ? l.Document.Description : l.Description,
                l.Debit, l.Credit, running
            });
        }
        return new(title, headers, rows,
            $"گردش بدهکار: {PersianNumberHelper.FormatMoneyRial(lines.Sum(x => x.Debit))} | گردش بستانکار: {PersianNumberHelper.FormatMoneyRial(lines.Sum(x => x.Credit))} | مانده: {PersianNumberHelper.FormatMoneyRial(running)}");
    }

    // 5. دریافت از مشتریان
    public GenericReportResult GetCustomerReceipts(int fiscalYearId, DateTime? from, DateTime? to, string? search = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Receipts.Include(r => r.OperationType).Include(r => r.Customer).Include(r => r.Party).Include(r => r.TreasuryAccount)
            .Where(r => r.FiscalYearId == fiscalYearId && !r.IsCancelled
                        && (r.CustomerId != null || (r.OperationType != null && r.OperationType.Code == PaymentOperationCodes.ReceiveCustomer)));
        if (from.HasValue) q = q.Where(r => r.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(r => r.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        var list = q.OrderByDescending(r => r.Date).ThenByDescending(r => r.ReceiptNumber).ToList();
        if (!string.IsNullOrWhiteSpace(search))
            list = list.Where(r => (r.Party?.DisplayName ?? r.Customer?.Name ?? "").Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();

        var headers = new List<string> { "شماره رسید", "تاریخ", "مشتری / طرف حساب", "حساب مقصد", "روش", "مبلغ (ریال)", "مرجع" };
        var rows = list.Select(r => new List<object?>
        {
            r.ReceiptNumber, VoucherLabels.FormatJalali(r.Date),
            r.Party?.DisplayName ?? r.Customer?.Name ?? "—",
            r.TreasuryAccount?.Name ?? "—", VoucherLabels.LegacyType(r.Type), r.Amount, r.ReferenceNumber ?? "—"
        }).ToList();
        return new("گزارش دریافت از مشتریان", headers, rows,
            $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع کل: {PersianNumberHelper.FormatMoneyRial(list.Sum(x => x.Amount))}");
    }

    // 6. پرداخت به تأمین‌کنندگان
    public GenericReportResult GetSupplierPayments(int fiscalYearId, DateTime? from, DateTime? to, string? search = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.Payments.Include(p => p.OperationType).Include(p => p.Supplier).Include(p => p.Party).Include(p => p.TreasuryAccount)
            .Where(p => p.FiscalYearId == fiscalYearId && !p.IsCancelled
                        && (p.SupplierId != null || (p.OperationType != null && p.OperationType.Code == PaymentOperationCodes.PaySupplier)));
        if (from.HasValue) q = q.Where(p => p.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(p => p.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        var list = q.OrderByDescending(p => p.Date).ThenByDescending(p => p.PaymentNumber).ToList();
        if (!string.IsNullOrWhiteSpace(search))
            list = list.Where(p => (p.Party?.DisplayName ?? p.Supplier?.Name ?? "").Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();

        var headers = new List<string> { "شماره رسید", "تاریخ", "تأمین‌کننده", "حساب مبدأ", "مبلغ خالص", "تخفیف دریافتی", "مرجع" };
        var rows = list.Select(p => new List<object?>
        {
            p.PaymentNumber, VoucherLabels.FormatJalali(p.Date),
            p.Party?.DisplayName ?? p.Supplier?.Name ?? "—",
            p.TreasuryAccount?.Name ?? "—", p.Amount, p.DiscountAmount, p.ReferenceNumber ?? "—"
        }).ToList();
        return new("گزارش پرداخت به تأمین‌کنندگان", headers, rows,
            $"تعداد: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع پرداخت: {PersianNumberHelper.FormatMoneyRial(list.Sum(x => x.Amount))} | تخفیف: {PersianNumberHelper.FormatMoneyRial(list.Sum(x => x.DiscountAmount))}");
    }

    // 7. دریافت و پرداخت سایر
    public GenericReportResult GetOtherReceiptsAndPayments(int fiscalYearId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var recQ = db.Receipts.Include(r => r.OperationType).Include(r => r.TreasuryAccount)
            .Where(r => r.FiscalYearId == fiscalYearId && !r.IsCancelled && r.TransferGroupId == null
                        && r.OperationType != null && r.OperationType.Code == PaymentOperationCodes.ReceiveOther);
        var payQ = db.Payments.Include(p => p.OperationType).Include(p => p.TreasuryAccount)
            .Where(p => p.FiscalYearId == fiscalYearId && !p.IsCancelled && p.TransferGroupId == null
                        && p.OperationType != null && p.OperationType.Code == PaymentOperationCodes.PayOther);
        if (from.HasValue) { recQ = recQ.Where(r => r.Date >= from.Value.Date); payQ = payQ.Where(p => p.Date >= from.Value.Date); }
        if (to.HasValue) { var t = to.Value.Date.AddDays(1).AddTicks(-1); recQ = recQ.Where(r => r.Date <= t); payQ = payQ.Where(p => p.Date <= t); }

        var headers = new List<string> { "جهت", "شماره", "تاریخ", "نوع", "حساب", "مبلغ (ریال)", "شرح" };
        var rows = new List<List<object?>>();
        var recs = recQ.ToList();
        var pays = payQ.ToList();
        foreach (var r in recs)
            rows.Add(new() { "دریافت سایر", r.ReceiptNumber, VoucherLabels.FormatJalali(r.Date), r.OperationType?.Title ?? "—", r.TreasuryAccount?.Name ?? "—", r.Amount, r.Description });
        foreach (var p in pays)
            rows.Add(new() { "پرداخت سایر", p.PaymentNumber, VoucherLabels.FormatJalali(p.Date), p.OperationType?.Title ?? "—", p.TreasuryAccount?.Name ?? "—", p.Amount, p.Description });

        return new("گزارش دریافت و پرداخت سایر", headers, rows,
            $"جمع دریافت سایر: {PersianNumberHelper.FormatMoneyRial(recs.Sum(x => x.Amount))} | جمع پرداخت سایر: {PersianNumberHelper.FormatMoneyRial(pays.Sum(x => x.Amount))}");
    }

    // 8. انتقال‌های بین حساب‌ها
    public GenericReportResult GetAccountTransfers(int fiscalYearId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var accNames = db.TreasuryAccounts.ToDictionary(t => t.Id, t => t.Name);
        var q = db.Payments.Include(p => p.OperationType)
            .Where(p => p.FiscalYearId == fiscalYearId && p.TransferGroupId != null);
        if (from.HasValue) q = q.Where(p => p.Date >= from.Value.Date);
        if (to.HasValue) q = q.Where(p => p.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        var list = q.OrderByDescending(p => p.Date).ThenByDescending(p => p.PaymentNumber).ToList();

        var headers = new List<string> { "شماره", "تاریخ", "نوع انتقال", "از حساب", "به حساب", "مبلغ (ریال)", "کارمزد بانکی", "وضعیت", "شرح" };
        var rows = list.Select(p => new List<object?>
        {
            p.PaymentNumber, VoucherLabels.FormatJalali(p.Date),
            p.OperationType?.Title ?? "انتقال",
            accNames.GetValueOrDefault(p.TreasuryAccountId, "—"),
            p.CounterpartyTreasuryAccountId.HasValue ? accNames.GetValueOrDefault(p.CounterpartyTreasuryAccountId.Value, "—") : "—",
            p.Amount, p.BankFeeAmount, VoucherLabels.Status(p.IsCancelled), p.Description
        }).ToList();
        return new("گزارش انتقال‌های بین حساب‌ها", headers, rows,
            $"تعداد انتقال‌های فعال: {PersianNumberHelper.ToPersianDigits(list.Count(x => !x.IsCancelled).ToString())} | جمع انتقال: {PersianNumberHelper.FormatMoneyRial(list.Where(x => !x.IsCancelled).Sum(x => x.Amount))}");
    }

    // 9. عملکرد صندوقداران
    public GenericReportResult GetCashierPerformance(int fiscalYearId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var recQ = db.Receipts.Where(r => r.FiscalYearId == fiscalYearId && !r.IsCancelled);
        var payQ = db.Payments.Where(p => p.FiscalYearId == fiscalYearId && !p.IsCancelled);
        if (from.HasValue) { recQ = recQ.Where(r => r.Date >= from.Value.Date); payQ = payQ.Where(p => p.Date >= from.Value.Date); }
        if (to.HasValue) { var t = to.Value.Date.AddDays(1).AddTicks(-1); recQ = recQ.Where(r => r.Date <= t); payQ = payQ.Where(p => p.Date <= t); }

        var recs = recQ.ToList();
        var pays = payQ.ToList();
        var users = recs.Select(r => string.IsNullOrWhiteSpace(r.CreatedBy) ? "نامشخص" : r.CreatedBy!)
            .Union(pays.Select(p => string.IsNullOrWhiteSpace(p.CreatedBy) ? "نامشخص" : p.CreatedBy!))
            .Distinct().OrderBy(u => u).ToList();

        var headers = new List<string> { "کاربر / صندوقدار", "تعداد دریافت", "جمع دریافت (ریال)", "تعداد پرداخت", "جمع پرداخت (ریال)", "خالص عملکرد" };
        var rows = users.Select(u =>
        {
            var ur = recs.Where(r => (string.IsNullOrWhiteSpace(r.CreatedBy) ? "نامشخص" : r.CreatedBy!) == u).ToList();
            var up = pays.Where(p => (string.IsNullOrWhiteSpace(p.CreatedBy) ? "نامشخص" : p.CreatedBy!) == u).ToList();
            var rSum = ur.Sum(x => x.Amount);
            var pSum = up.Sum(x => x.Amount);
            return new List<object?> { u, ur.Count, rSum, up.Count, pSum, rSum - pSum };
        }).ToList();

        return new("گزارش عملکرد صندوقداران", headers, rows,
            $"تعداد صندوقداران: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())}");
    }

    // 10. رسیدهای ابطال‌شده
    public GenericReportResult GetCancelledVouchers(int fiscalYearId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var recQ = db.Receipts.Include(r => r.OperationType).Include(r => r.Party).Include(r => r.Customer).Include(r => r.Supplier)
            .Where(r => r.FiscalYearId == fiscalYearId && r.IsCancelled);
        var payQ = db.Payments.Include(p => p.OperationType).Include(p => p.Party).Include(p => p.Supplier).Include(p => p.Customer)
            .Where(p => p.FiscalYearId == fiscalYearId && p.IsCancelled);
        if (from.HasValue) { recQ = recQ.Where(r => r.Date >= from.Value.Date); payQ = payQ.Where(p => p.Date >= from.Value.Date); }
        if (to.HasValue) { var t = to.Value.Date.AddDays(1).AddTicks(-1); recQ = recQ.Where(r => r.Date <= t); payQ = payQ.Where(p => p.Date <= t); }

        var recs = recQ.ToList();
        var pays = payQ.ToList();
        var headers = new List<string> { "نوع رسید", "شماره", "تاریخ", "عملیات", "طرف حساب", "مبلغ (ریال)", "علت ابطال" };
        var rows = new List<List<object?>>();
        foreach (var r in recs)
            rows.Add(new() { "رسید دریافت", r.ReceiptNumber, VoucherLabels.FormatJalali(r.Date), r.OperationType?.Title ?? "—", r.Party?.DisplayName ?? r.Customer?.Name ?? r.Supplier?.Name ?? "—", r.Amount, r.CancelReason ?? "—" });
        foreach (var p in pays)
            rows.Add(new() { "رسید پرداخت", p.PaymentNumber, VoucherLabels.FormatJalali(p.Date), p.OperationType?.Title ?? "—", p.Party?.DisplayName ?? p.Supplier?.Name ?? p.Customer?.Name ?? "—", p.Amount, p.CancelReason ?? "—" });

        return new("گزارش رسیدهای ابطال‌شده", headers, rows,
            $"تعداد ابطال‌شده‌ها: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())} | جمع مبالغ: {PersianNumberHelper.FormatMoneyRial(recs.Sum(x => x.Amount) + pays.Sum(x => x.Amount))}");
    }

    // 11. رسیدهای مرتبط با فاکتورها
    public GenericReportResult GetInvoiceLinkedVouchers(int fiscalYearId, DateTime? from, DateTime? to)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.VoucherAllocations
            .Include(a => a.Receipt)
            .Include(a => a.Payment)
            .Include(a => a.SalesInvoice)
            .Include(a => a.PurchaseInvoice)
            .Include(a => a.SalesReturn)
            .Include(a => a.PurchaseReturn)
            .Where(a => (a.Receipt != null && a.Receipt.FiscalYearId == fiscalYearId)
                        || (a.Payment != null && a.Payment.FiscalYearId == fiscalYearId));

        var allocs = q.ToList();
        var headers = new List<string> { "نوع رسید", "شماره رسید", "تاریخ رسید", "نوع فاکتور/سند", "شماره فاکتور", "مبلغ تسویه‌شده", "وضعیت رسید" };
        var rows = new List<List<object?>>();

        foreach (var a in allocs)
        {
            var isRec = a.Receipt is not null;
            var date = isRec ? a.Receipt!.Date : a.Payment!.Date;
            if (from.HasValue && date.Date < from.Value.Date) continue;
            if (to.HasValue && date.Date > to.Value.Date) continue;

            string targetType = a.SalesInvoice is not null ? "فاکتور فروش"
                : a.PurchaseInvoice is not null ? "فاکتور خرید"
                : a.SalesReturn is not null ? "برگشت از فروش"
                : a.PurchaseReturn is not null ? "برگشت از خرید" : "سند";
            int targetNo = a.SalesInvoice?.InvoiceNumber
                ?? a.PurchaseInvoice?.InvoiceNumber
                ?? a.SalesReturn?.ReturnNumber
                ?? a.PurchaseReturn?.ReturnNumber ?? 0;

            rows.Add(new()
            {
                isRec ? "رسید دریافت" : "رسید پرداخت",
                isRec ? a.Receipt!.ReceiptNumber : a.Payment!.PaymentNumber,
                VoucherLabels.FormatJalali(date),
                targetType,
                targetNo,
                a.AllocatedAmount,
                VoucherLabels.Status(isRec ? a.Receipt!.IsCancelled : a.Payment!.IsCancelled),
            });
        }

        // Also include legacy direct SalesInvoiceId/PurchaseInvoiceId receipts/payments with no VoucherAllocation rows
        var recIdsWithAlloc = allocs.Where(a => a.ReceiptId.HasValue).Select(a => a.ReceiptId!.Value).ToHashSet();
        var payIdsWithAlloc = allocs.Where(a => a.PaymentId.HasValue).Select(a => a.PaymentId!.Value).ToHashSet();

        var legRecs = db.Receipts.Include(r => r.SalesInvoice)
            .Where(r => r.FiscalYearId == fiscalYearId && r.SalesInvoiceId != null && !recIdsWithAlloc.Contains(r.Id));
        if (from.HasValue) legRecs = legRecs.Where(r => r.Date >= from.Value.Date);
        if (to.HasValue) legRecs = legRecs.Where(r => r.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        foreach (var r in legRecs.ToList())
            rows.Add(new() { "رسید دریافت", r.ReceiptNumber, VoucherLabels.FormatJalali(r.Date), "فاکتور فروش", r.SalesInvoice?.InvoiceNumber ?? 0, r.Amount, VoucherLabels.Status(r.IsCancelled) });

        var legPays = db.Payments.Include(p => p.PurchaseInvoice)
            .Where(p => p.FiscalYearId == fiscalYearId && p.PurchaseInvoiceId != null && !payIdsWithAlloc.Contains(p.Id));
        if (from.HasValue) legPays = legPays.Where(p => p.Date >= from.Value.Date);
        if (to.HasValue) legPays = legPays.Where(p => p.Date <= to.Value.Date.AddDays(1).AddTicks(-1));
        foreach (var p in legPays.ToList())
            rows.Add(new() { "رسید پرداخت", p.PaymentNumber, VoucherLabels.FormatJalali(p.Date), "فاکتور خرید", p.PurchaseInvoice?.InvoiceNumber ?? 0, p.Amount, VoucherLabels.Status(p.IsCancelled) });

        return new("گزارش رسیدهای مرتبط با فاکتورها", headers, rows,
            $"تعداد ارتباط‌ها: {PersianNumberHelper.ToPersianDigits(rows.Count.ToString())}");
    }
}
