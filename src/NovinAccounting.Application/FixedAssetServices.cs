using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

#region Modules 8 & 9: ورود و خروج دارایی ثابت (Fixed Asset Entry & Disposal)

public static class FixedAssetLabels
{
    public static string Status(FixedAssetStatus s) => s switch
    {
        FixedAssetStatus.Active => "فعال",
        FixedAssetStatus.PartiallyDisposed => "خروج جزئی",
        FixedAssetStatus.Disposed => "خارج‌شده",
        FixedAssetStatus.Cancelled => "ابطال‌شده",
        _ => "—",
    };

    public static string Settlement(AssetSettlementKind k) => k switch
    {
        AssetSettlementKind.Cash => "نقدی / بانکی",
        AssetSettlementKind.Credit => "نسیه (اعتباری)",
        AssetSettlementKind.Mixed => "ترکیبی",
        _ => "—",
    };

    public static string DisposalReason(AssetDisposalReason r) => r switch
    {
        AssetDisposalReason.Sale => "فروش",
        AssetDisposalReason.Transfer => "واگذاری / انتقال",
        AssetDisposalReason.Scrap => "اسقاط",
        _ => "—",
    };
}

public class AssetGroupService
{
    private readonly string _dbPath;
    public AssetGroupService(string dbPath) => _dbPath = dbPath;

    public static void EnsureDefaultGroups(NovinDbContext db, int fiscalYearId)
    {
        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);
        var deprAcc = db.Accounts.FirstOrDefault(a => a.FiscalYearId == fiscalYearId && a.Code == "1490");
        var defaults = new (string Code, string Name, string LedgerCode, string Desc)[]
        {
            ("FA-EQP", "اثاثه و تجهیزات", "1410", "تجهیزات اداری، کامپیوتر و اثاثیه"),
            ("FA-MCH", "ماشین‌آلات و وسایل نقلیه", "1420", "ماشین‌آلات، ابزار صنعتی و خودرو"),
            ("FA-BLD", "ساختمان و تأسیسات", "1430", "املاک، ساختمان و تأسیسات ثابت"),
        };

        var existing = db.AssetGroups.Select(g => g.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = false;
        foreach (var d in defaults)
        {
            if (existing.Contains(d.Code)) continue;
            var ledger = db.Accounts.FirstOrDefault(a => a.FiscalYearId == fiscalYearId && a.Code == d.LedgerCode);
            if (ledger is null) continue;
            db.AssetGroups.Add(new AssetGroup
            {
                Code = d.Code,
                Name = d.Name,
                LedgerAccountId = ledger.Id,
                AccumulatedDepreciationAccountId = deprAcc?.Id,
                IsActive = true,
                Description = d.Desc,
            });
            added = true;
        }
        if (added) db.SaveChanges();
    }

    public List<AssetGroup> GetAll(bool includeInactive = true)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.AssetGroups
            .Include(g => g.LedgerAccount)
            .Include(g => g.AccumulatedDepreciationAccount)
            .AsQueryable();
        if (!includeInactive) q = q.Where(g => g.IsActive);
        return q.OrderBy(g => g.Code).ThenBy(g => g.Name).ToList();
    }

    public AssetGroup Upsert(int fiscalYearId, int? id, string? code, string name, int ledgerAccountId, int? deprAccountId, string? description, bool isActive = true)
    {
        var cleanName = (name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(cleanName))
            throw new InvalidOperationException("عنوان گروه دارایی الزامی است.");

        using var db = new NovinDbContext(_dbPath);
        var ledger = db.Accounts.FirstOrDefault(a => a.Id == ledgerAccountId && a.FiscalYearId == fiscalYearId)
            ?? throw new InvalidOperationException("حساب معین دارایی در سال مالی جاری یافت نشد.");
        if (ledger.IsGroup)
            throw new InvalidOperationException("حساب معین گروه دارایی نمی‌تواند حساب گروه باشد.");

        var cleanCode = string.IsNullOrWhiteSpace(code)
            ? $"FA-{(db.AssetGroups.Max(g => (int?)g.Id) ?? 0) + 1:00}"
            : BankHelper.NormalizeDigits(code).Trim().ToUpperInvariant();

        if (db.AssetGroups.Any(g => g.Code.ToLower() == cleanCode.ToLower() && (!id.HasValue || g.Id != id.Value)))
            throw new InvalidOperationException($"کد گروه دارایی «{cleanCode}» تکراری است.");

        AssetGroup grp;
        if (id.HasValue)
        {
            grp = db.AssetGroups.FirstOrDefault(g => g.Id == id.Value)
                ?? throw new InvalidOperationException("گروه دارایی یافت نشد.");
            grp.Code = cleanCode;
            grp.Name = cleanName;
            grp.LedgerAccountId = ledgerAccountId;
            grp.AccumulatedDepreciationAccountId = deprAccountId;
            grp.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            grp.IsActive = isActive;
        }
        else
        {
            grp = new AssetGroup
            {
                Code = cleanCode,
                Name = cleanName,
                LedgerAccountId = ledgerAccountId,
                AccumulatedDepreciationAccountId = deprAccountId,
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                IsActive = isActive,
            };
            db.AssetGroups.Add(grp);
        }

        db.SaveChanges();
        return grp;
    }

    public void Delete(int id)
    {
        using var db = new NovinDbContext(_dbPath);
        var grp = db.AssetGroups.FirstOrDefault(g => g.Id == id)
            ?? throw new InvalidOperationException("گروه دارایی یافت نشد.");
        if (db.FixedAssets.Any(a => a.AssetGroupId == id))
            throw new InvalidOperationException("در این گروه دارایی ثبت شده است و امکان حذف آن وجود ندارد.");
        db.AssetGroups.Remove(grp);
        db.SaveChanges();
    }
}

public sealed record FixedAssetPaymentLineInput(
    VoucherMethodKind Method,
    decimal Amount,
    int? TreasuryAccountId = null,
    string? CheckNumber = null,
    string? BankName = null,
    DateTime? DueDate = null,
    string? ReferenceNumber = null,
    string? Description = null);

public sealed record FixedAssetRequest(
    int FiscalYearId,
    DateTime AcquisitionDate,
    string? Code,
    string Name,
    int AssetGroupId,
    decimal Quantity,
    decimal UnitCost,
    decimal AccumulatedDepreciation,
    string? Specifications,
    int? VendorPartyId,
    AssetSettlementKind SettlementType,
    string? Notes,
    List<FixedAssetPaymentLineInput> PaymentLines,
    string CreatedBy = "system");

public sealed record FixedAssetListRow(
    FixedAsset Entity,
    string GroupName,
    string VendorName,
    string SettlementLabel,
    string StatusLabel,
    decimal BookValue,
    int? DocumentNumber);

public sealed record FixedAssetDetails(
    FixedAsset Asset,
    string GroupName,
    string VendorName,
    int? DocumentNumber,
    List<FixedAssetPaymentLine> PaymentLines,
    List<FixedAssetDisposal> Disposals,
    Dictionary<int, string> AccountNames);

public class FixedAssetService
{
    private readonly string _dbPath;
    public FixedAssetService(string dbPath) => _dbPath = dbPath;

    public int GetNextAssetNumber()
    {
        using var db = new NovinDbContext(_dbPath);
        return (db.FixedAssets.Max(a => (int?)a.AssetNumber) ?? 0) + 1;
    }

    public List<FixedAssetListRow> GetAll(
        int fiscalYearId,
        int? groupId = null,
        FixedAssetStatus? status = null,
        bool includeCancelled = true,
        string? search = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.FixedAssets
            .Include(a => a.AssetGroup)
            .Include(a => a.VendorParty)
            .Where(a => a.FiscalYearId == fiscalYearId);

        if (groupId.HasValue) q = q.Where(a => a.AssetGroupId == groupId.Value);
        if (status.HasValue) q = q.Where(a => a.Status == status.Value);
        if (!includeCancelled) q = q.Where(a => !a.IsCancelled);

        var items = q.OrderByDescending(a => a.AcquisitionDate).ThenByDescending(a => a.AssetNumber).ToList();
        var docMap = db.Documents
            .Where(d => d.FiscalYearId == fiscalYearId && d.ReferenceType == "FixedAsset")
            .ToDictionary(d => d.Id, d => d.DocumentNumber);

        var term = string.IsNullOrWhiteSpace(search) ? null : BankHelper.NormalizeDigits(search).Trim();
        var rows = new List<FixedAssetListRow>(items.Count);
        foreach (var a in items)
        {
            var gName = a.AssetGroup?.Name ?? "—";
            var vName = a.VendorParty?.DisplayName ?? "—";
            if (term is not null)
            {
                var hit = a.AssetNumber.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                          || a.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || a.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || gName.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || vName.Contains(term, StringComparison.OrdinalIgnoreCase);
                if (!hit) continue;
            }
            var bv = a.Quantity > 0m
                ? Math.Max(0m, (a.InitialValue - a.AccumulatedDepreciation) * (a.RemainingQuantity / a.Quantity))
                : 0m;
            int? docNo = a.AccountingDocumentId.HasValue && docMap.TryGetValue(a.AccountingDocumentId.Value, out var dn) ? dn : null;
            rows.Add(new(a, gName, vName, FixedAssetLabels.Settlement(a.SettlementType), FixedAssetLabels.Status(a.Status), bv, docNo));
        }
        return rows;
    }

    public FixedAssetDetails GetDetails(int assetId)
    {
        using var db = new NovinDbContext(_dbPath);
        var asset = db.FixedAssets
            .Include(a => a.AssetGroup)
            .Include(a => a.VendorParty)
            .Include(a => a.PaymentLines)
            .Include(a => a.Disposals)
            .FirstOrDefault(a => a.Id == assetId)
            ?? throw new InvalidOperationException("دارایی ثابت یافت نشد.");

        var accNames = db.TreasuryAccounts.ToDictionary(t => t.Id, t => t.Name);
        int? docNo = asset.AccountingDocumentId.HasValue
            ? db.Documents.Where(d => d.Id == asset.AccountingDocumentId.Value).Select(d => (int?)d.DocumentNumber).FirstOrDefault()
            : null;
        return new FixedAssetDetails(
            asset, asset.AssetGroup?.Name ?? "—", asset.VendorParty?.DisplayName ?? "—", docNo,
            asset.PaymentLines.OrderBy(p => p.Id).ToList(),
            asset.Disposals.OrderByDescending(d => d.DisposalDate).ToList(),
            accNames);
    }

    public FixedAsset Create(FixedAssetRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var asset = CreateCore(db, req, existing: null);
        tx.Commit();
        return asset;
    }

    public FixedAsset Update(int assetId, FixedAssetRequest req)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var existing = db.FixedAssets
            .Include(a => a.PaymentLines)
            .Include(a => a.Disposals)
            .FirstOrDefault(a => a.Id == assetId)
            ?? throw new InvalidOperationException("دارایی ثابت یافت نشد.");
        if (existing.IsCancelled)
            throw new InvalidOperationException("امکان ویرایش دارایی ابطال‌شده وجود ندارد.");
        if (existing.Disposals.Any(d => !d.IsCancelled))
            throw new InvalidOperationException("این دارایی دارای سند خروج فعال است و قابل ویرایش نیست.");

        PostingGuards.EnsureFiscalYearOpen(db, existing.FiscalYearId);
        ReverseAssetEntryEffects(db, existing, req.AcquisitionDate, "ویرایش ورود دارایی", req.CreatedBy);

        db.FixedAssetPaymentLines.RemoveRange(existing.PaymentLines);
        existing.PaymentLines.Clear();
        db.SaveChanges();

        var updated = CreateCore(db, req, existing);
        tx.Commit();
        return updated;
    }

    public void Cancel(int assetId, string reason, string username = "system")
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var existing = db.FixedAssets
            .Include(a => a.PaymentLines)
            .Include(a => a.Disposals)
            .FirstOrDefault(a => a.Id == assetId)
            ?? throw new InvalidOperationException("دارایی ثابت یافت نشد.");
        if (existing.IsCancelled)
            throw new InvalidOperationException("این دارایی قبلاً ابطال شده است.");
        if (existing.Disposals.Any(d => !d.IsCancelled))
            throw new InvalidOperationException("تا زمانی که سند خروج فعال برای این دارایی وجود دارد، امکان ابطال آن نیست.");

        PostingGuards.EnsureFiscalYearOpen(db, existing.FiscalYearId);
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال سند ورود دارایی" : reason.Trim();
        ReverseAssetEntryEffects(db, existing, DateTime.Today, cleanReason, username);

        existing.IsCancelled = true;
        existing.Status = FixedAssetStatus.Cancelled;
        existing.CancelledAt = DateTime.UtcNow;
        existing.CancelReason = cleanReason;
        BankHelper.LogAudit(db, username, "FixedAsset.Cancel", $"ابطال ورود دارایی #{existing.AssetNumber}: {cleanReason}");
        db.SaveChanges();
        tx.Commit();
    }

    private FixedAsset CreateCore(NovinDbContext db, FixedAssetRequest req, FixedAsset? existing)
    {
        var name = (req.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("نام دارایی ثابت الزامی است.");
        if (req.Quantity <= 0m)
            throw new InvalidOperationException("تعداد دارایی باید بزرگ‌تر از صفر باشد.");
        if (req.UnitCost <= 0m)
            throw new InvalidOperationException("بهای تمام‌شده هر واحد باید بزرگ‌تر از صفر باشد.");
        if (req.AccumulatedDepreciation < 0m)
            throw new InvalidOperationException("استهلاک انباشته نمی‌تواند منفی باشد.");

        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);
        AssetGroupService.EnsureDefaultGroups(db, req.FiscalYearId);

        var grp = db.AssetGroups.FirstOrDefault(g => g.Id == req.AssetGroupId)
            ?? throw new InvalidOperationException("گروه دارایی انتخاب‌شده یافت نشد.");
        if (!grp.IsActive)
            throw new InvalidOperationException($"گروه دارایی «{grp.Name}» غیرفعال است.");

        var initialValue = req.Quantity * req.UnitCost;
        if (req.AccumulatedDepreciation > initialValue)
            throw new InvalidOperationException("استهلاک انباشته نمی‌تواند بیشتر از ارزش اولیه دارایی باشد.");

        int? vendorPartyId = null, vendorSupId = null, vendorCustId = null;
        string vendorName = "";
        int vendorLedgerId = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "2111").Id;
        if (req.VendorPartyId.HasValue)
        {
            var resolved = TreasuryBalanceHelper.ResolveParty(db, req.FiscalYearId, req.VendorPartyId, null, null, preferReceivable: false);
            vendorPartyId = resolved.PartyId;
            vendorSupId = resolved.SupplierId;
            vendorCustId = resolved.CustomerId;
            vendorName = resolved.Name;
            vendorLedgerId = resolved.DefaultLedgerId;
        }

        var payLines = req.PaymentLines?.Where(l => l.Amount > 0m).ToList() ?? new List<FixedAssetPaymentLineInput>();
        var paidTotal = payLines.Sum(l => l.Amount);
        var creditTotal = initialValue - paidTotal;

        if (paidTotal > initialValue + 0.01m)
            throw new InvalidOperationException("جمع مبالغ پرداختی نمی‌تواند بیشتر از ارزش کل دارایی باشد.");
        if (req.SettlementType == AssetSettlementKind.Cash && Math.Abs(creditTotal) > 0.01m)
            throw new InvalidOperationException("در خرید نقدی دارایی، جمع مبالغ پرداختی باید برابر ارزش کل دارایی باشد.");
        if (creditTotal > 0.01m && !vendorPartyId.HasValue)
            throw new InvalidOperationException("در خرید نسیه یا ترکیبی دارایی، انتخاب فروشنده (طرف حساب) الزامی است.");

        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();
        var now = DateTime.UtcNow;

        FixedAsset asset;
        if (existing is null)
        {
            var nextNo = (db.FixedAssets.Max(a => (int?)a.AssetNumber) ?? 0) + 1;
            asset = new FixedAsset
            {
                AssetNumber = nextNo,
                CreatedBy = user,
                CreatedAt = now,
            };
            db.FixedAssets.Add(asset);
        }
        else
        {
            asset = existing;
        }

        var code = string.IsNullOrWhiteSpace(req.Code)
            ? $"AST-{asset.AssetNumber:0000}"
            : BankHelper.NormalizeDigits(req.Code).Trim();
        var existingId = existing?.Id;
        if (db.FixedAssets.Any(a => a.Code.ToLower() == code.ToLower() && (!existingId.HasValue || a.Id != existingId.Value)))
            throw new InvalidOperationException($"کد دارایی «{code}» قبلاً ثبت شده است.");

        asset.Code = code;
        asset.Name = name;
        asset.AssetGroupId = grp.Id;
        asset.AcquisitionDate = req.AcquisitionDate;
        asset.Quantity = req.Quantity;
        asset.RemainingQuantity = req.Quantity;
        asset.UnitCost = req.UnitCost;
        asset.InitialValue = initialValue;
        asset.AccumulatedDepreciation = req.AccumulatedDepreciation;
        asset.Specifications = string.IsNullOrWhiteSpace(req.Specifications) ? null : req.Specifications.Trim();
        asset.VendorPartyId = vendorPartyId;
        asset.SettlementType = req.SettlementType;
        asset.Status = FixedAssetStatus.Active;
        asset.Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
        asset.IsCancelled = false;
        asset.CancelledAt = null;
        asset.CancelReason = null;
        asset.FiscalYearId = req.FiscalYearId;
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>
        {
            new(grp.LedgerAccountId, initialValue, 0m,
                $"ورود دارایی ثابت #{asset.AssetNumber} ({name})",
                CustomerId: vendorCustId, SupplierId: vendorSupId, PartyId: vendorPartyId),
        };

        var createdBankTxns = new List<BankTransaction>();
        var notesPayable = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "2113");

        foreach (var l in payLines)
        {
            if (l.Method == VoucherMethodKind.Check)
            {
                var chkNo = BankHelper.NormalizeDigits(l.CheckNumber ?? "").Trim();
                if (string.IsNullOrWhiteSpace(chkNo))
                    throw new InvalidOperationException("شماره چک پرداختی خرید دارایی الزامی است.");
                TreasuryAccount? bank = l.TreasuryAccountId.HasValue
                    ? db.TreasuryAccounts.FirstOrDefault(t => t.Id == l.TreasuryAccountId.Value)
                    : null;
                var check = new Check
                {
                    Type = CheckType.Payable,
                    CheckKind = CheckKind.Normal,
                    Status = CheckStatus.InHand,
                    CheckNumber = chkNo,
                    BankName = l.BankName ?? bank?.BankName,
                    Amount = l.Amount,
                    IssueDate = req.AcquisitionDate,
                    DueDate = l.DueDate ?? req.AcquisitionDate,
                    SupplierId = vendorSupId,
                    CustomerId = vendorCustId,
                    PartyId = vendorPartyId,
                    TreasuryAccountId = bank?.Id,
                    Description = $"چک پرداختی خرید دارایی #{asset.AssetNumber} - {name}",
                    FiscalYearId = req.FiscalYearId,
                    CreatedBy = user,
                    CreatedAt = now,
                };
                db.Checks.Add(check);
                db.SaveChanges();
                BankHelper.RecordCheckStatusHistory(db, check.Id, req.AcquisitionDate, null, CheckStatus.InHand, bank?.Id, null,
                    $"صدور چک پرداختی {chkNo} بابت خرید دارایی {name}", user);

                journal.Add(new(notesPayable.Id, 0m, l.Amount, $"صدور چک {chkNo} خرید دارایی {name}",
                    CustomerId: vendorCustId, SupplierId: vendorSupId, PartyId: vendorPartyId));
                db.FixedAssetPaymentLines.Add(new FixedAssetPaymentLine
                {
                    FixedAssetId = asset.Id, Method = l.Method, Amount = l.Amount,
                    TreasuryAccountId = bank?.Id, CheckId = check.Id, ReferenceNumber = chkNo, Description = l.Description,
                });
            }
            else
            {
                if (!l.TreasuryAccountId.HasValue)
                    throw new InvalidOperationException("برای پرداخت نقدی یا بانکی خرید دارایی، انتخاب حساب صندوق/بانک الزامی است.");
                var acc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == l.TreasuryAccountId.Value)
                    ?? throw new InvalidOperationException("حساب صندوق/بانک انتخاب‌شده یافت نشد.");
                BankHelper.EnsureAccountActive(acc);

                journal.Add(new(acc.LedgerAccountId, 0m, l.Amount, $"پرداخت خرید دارایی {name} از {acc.Name}"));
                if (acc.Type == TreasuryAccountType.Bank)
                {
                    var bt = new BankTransaction
                    {
                        TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                        Date = req.AcquisitionDate,
                        TreasuryAccountId = acc.Id,
                        Type = BankTransactionType.Payment,
                        Direction = BankTransactionDirection.Out,
                        Amount = l.Amount,
                        ReferenceNumber = l.ReferenceNumber,
                        Description = $"خرید دارایی ثابت #{asset.AssetNumber} - {name}",
                        PartyId = vendorPartyId,
                        SupplierId = vendorSupId,
                        CustomerId = vendorCustId,
                        FiscalYearId = req.FiscalYearId,
                        CreatedBy = user,
                        CreatedAt = now,
                    };
                    db.BankTransactions.Add(bt);
                    createdBankTxns.Add(bt);
                }

                db.FixedAssetPaymentLines.Add(new FixedAssetPaymentLine
                {
                    FixedAssetId = asset.Id, Method = l.Method, Amount = l.Amount,
                    TreasuryAccountId = acc.Id, ReferenceNumber = l.ReferenceNumber, Description = l.Description,
                });
            }
        }

        if (creditTotal > 0.01m)
        {
            journal.Add(new(vendorLedgerId, 0m, creditTotal,
                $"بدهی خرید نسیه دارایی ثابت #{asset.AssetNumber} به {vendorName}",
                CustomerId: vendorCustId, SupplierId: vendorSupId, PartyId: vendorPartyId));
        }

        PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
        var doc = new AccountingEngine().CreateDocument(
            PostingGuards.NextDocNumber(db, req.FiscalYearId), req.AcquisitionDate,
            $"سند ورود دارایی ثابت #{asset.AssetNumber} - {name}",
            req.FiscalYearId, journal, isAutomatic: true, "FixedAsset", asset.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        asset.AccountingDocumentId = doc.Id;
        foreach (var bt in createdBankTxns)
            bt.AccountingDocumentId = doc.Id;

        BankHelper.LogAudit(db, user, existing is null ? "FixedAsset.Create" : "FixedAsset.Update",
            $"ثبت ورود دارایی #{asset.AssetNumber} ({name}) به ارزش {PersianNumberHelper.FormatMoney(initialValue)}");
        db.SaveChanges();
        return asset;
    }

    private static void ReverseAssetEntryEffects(NovinDbContext db, FixedAsset asset, DateTime reversalDate, string reason, string username)
    {
        foreach (var pl in asset.PaymentLines.Where(p => p.CheckId.HasValue))
        {
            var chk = db.Checks.FirstOrDefault(c => c.Id == pl.CheckId!.Value);
            if (chk is null) continue;
            if (chk.Status == CheckStatus.Cleared)
                throw new InvalidOperationException($"چک شماره {chk.CheckNumber} مربوط به خرید این دارایی قبلاً وصول شده و قابل ابطال نیست.");
            if (chk.Status != CheckStatus.Cancelled)
            {
                var prev = chk.Status;
                chk.Status = CheckStatus.Cancelled;
                BankHelper.RecordCheckStatusHistory(db, chk.Id, reversalDate, prev, CheckStatus.Cancelled, chk.TreasuryAccountId, null,
                    $"ابطال چک بابت ابطال/ویرایش دارایی #{asset.AssetNumber}: {reason}", username);
            }
        }

        if (asset.AccountingDocumentId.HasValue)
        {
            var origDoc = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == asset.AccountingDocumentId.Value);
            if (origDoc is not null && origDoc.Status == DocumentStatus.Posted)
            {
                var revLines = origDoc.Lines
                    .Select(l => new AccountingEngine.JournalLine(
                        l.AccountId, l.Credit, l.Debit, $"برگشت: {l.Description}",
                        l.CustomerId, l.SupplierId, l.PartyId))
                    .ToList();
                var revDoc = new AccountingEngine().CreateDocument(
                    PostingGuards.NextDocNumber(db, asset.FiscalYearId), reversalDate,
                    $"سند برگشتی ورود دارایی #{asset.AssetNumber} - {reason}",
                    asset.FiscalYearId, revLines, isAutomatic: true, "FixedAssetReversal", asset.Id);
                db.Documents.Add(revDoc);
                origDoc.Status = DocumentStatus.Reversed;
                db.SaveChanges();

                foreach (var bt in db.BankTransactions.Where(t => t.AccountingDocumentId == origDoc.Id && !t.IsCancelled))
                {
                    bt.IsCancelled = true;
                    bt.CancelledAt = DateTime.UtcNow;
                    bt.CancelReason = reason;
                }
            }
        }
        db.SaveChanges();
    }
}

public sealed record FixedAssetDisposalRequest(
    int FiscalYearId,
    int FixedAssetId,
    DateTime DisposalDate,
    decimal Quantity,
    AssetDisposalReason Reason,
    decimal SaleAmount,
    int? BuyerPartyId,
    VoucherMethodKind? ReceiptMethod,
    int? TreasuryAccountId,
    string? ReferenceNumber,
    string Description,
    string CreatedBy = "system");

public sealed record FixedAssetDisposalListRow(
    FixedAssetDisposal Entity,
    string AssetCode,
    string AssetName,
    string ReasonLabel,
    string BuyerName,
    string GainLossLabel,
    int? DocumentNumber,
    string StatusLabel);

public class FixedAssetDisposalService
{
    private readonly string _dbPath;
    public FixedAssetDisposalService(string dbPath) => _dbPath = dbPath;

    public List<FixedAssetDisposalListRow> GetAll(
        int fiscalYearId,
        AssetDisposalReason? reason = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        bool includeCancelled = true,
        string? search = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var q = db.FixedAssetDisposals
            .Include(d => d.FixedAsset)
            .Include(d => d.BuyerParty)
            .Where(d => d.FiscalYearId == fiscalYearId);

        if (reason.HasValue) q = q.Where(d => d.Reason == reason.Value);
        if (fromDate.HasValue) q = q.Where(d => d.DisposalDate >= fromDate.Value.Date);
        if (toDate.HasValue) q = q.Where(d => d.DisposalDate <= toDate.Value.Date.AddDays(1).AddTicks(-1));
        if (!includeCancelled) q = q.Where(d => !d.IsCancelled);

        var items = q.OrderByDescending(d => d.DisposalDate).ThenByDescending(d => d.DisposalNumber).ToList();
        var docMap = db.Documents
            .Where(d => d.FiscalYearId == fiscalYearId && d.ReferenceType == "FixedAssetDisposal")
            .ToDictionary(d => d.Id, d => d.DocumentNumber);

        var term = string.IsNullOrWhiteSpace(search) ? null : BankHelper.NormalizeDigits(search).Trim();
        var rows = new List<FixedAssetDisposalListRow>(items.Count);
        foreach (var d in items)
        {
            var code = d.FixedAsset?.Code ?? "—";
            var name = d.FixedAsset?.Name ?? "—";
            var buyer = d.BuyerParty?.DisplayName ?? "—";
            if (term is not null)
            {
                var hit = d.DisposalNumber.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                          || code.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || name.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || buyer.Contains(term, StringComparison.OrdinalIgnoreCase)
                          || (d.Description ?? "").Contains(term, StringComparison.OrdinalIgnoreCase);
                if (!hit) continue;
            }
            var glLabel = Math.Abs(d.GainOrLoss) < 0.01m
                ? "سربه‌سر"
                : (d.GainOrLoss > 0m ? $"سود: {PersianNumberHelper.FormatMoney(d.GainOrLoss)}" : $"زیان: {PersianNumberHelper.FormatMoney(Math.Abs(d.GainOrLoss))}");
            int? docNo = d.AccountingDocumentId.HasValue && docMap.TryGetValue(d.AccountingDocumentId.Value, out var dn) ? dn : null;
            rows.Add(new(d, code, name, FixedAssetLabels.DisposalReason(d.Reason), buyer, glLabel, docNo, d.IsCancelled ? "ابطال‌شده" : "تأییدشده"));
        }
        return rows;
    }

    public FixedAssetDisposal CreateDisposal(FixedAssetDisposalRequest req)
    {
        if (req.Quantity <= 0m)
            throw new InvalidOperationException("تعداد خروج دارایی باید بزرگ‌تر از صفر باشد.");
        if (req.SaleAmount < 0m)
            throw new InvalidOperationException("مبلغ فروش نمی‌تواند منفی باشد.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        PostingGuards.EnsureFiscalYearOpen(db, req.FiscalYearId);
        FiscalYearService.EnsureStandardAccounts(db, req.FiscalYearId);

        var asset = db.FixedAssets
            .Include(a => a.AssetGroup)
            .FirstOrDefault(a => a.Id == req.FixedAssetId)
            ?? throw new InvalidOperationException("دارایی ثابت انتخاب‌شده یافت نشد.");
        if (asset.IsCancelled || asset.Status == FixedAssetStatus.Disposed)
            throw new InvalidOperationException("این دارایی فعال نیست و امکان ثبت خروج جدید برای آن وجود ندارد.");
        if (req.Quantity > asset.RemainingQuantity + 0.0001m)
            throw new InvalidOperationException($"تعداد خروجی ({req.Quantity}) بیشتر از تعداد باقی‌مانده دارایی ({asset.RemainingQuantity}) است.");

        var ratio = asset.Quantity > 0m ? req.Quantity / asset.Quantity : 1m;
        var costRemoved = Math.Round(asset.InitialValue * ratio, 2);
        var deprRemoved = Math.Round(asset.AccumulatedDepreciation * ratio, 2);
        var bookValue = Math.Max(0m, costRemoved - deprRemoved);
        var saleAmount = req.Reason == AssetDisposalReason.Sale ? req.SaleAmount : 0m;
        var gainOrLoss = saleAmount - bookValue;

        int? buyerPartyId = null, buyerCustId = null, buyerSupId = null;
        string buyerName = "";
        int buyerLedgerId = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "1210").Id;
        if (req.BuyerPartyId.HasValue)
        {
            var resolved = TreasuryBalanceHelper.ResolveParty(db, req.FiscalYearId, req.BuyerPartyId, null, null, preferReceivable: true);
            buyerPartyId = resolved.PartyId;
            buyerCustId = resolved.CustomerId;
            buyerSupId = resolved.SupplierId;
            buyerName = resolved.Name;
            buyerLedgerId = resolved.DefaultLedgerId;
        }

        if (req.Reason == AssetDisposalReason.Sale && saleAmount > 0m)
        {
            if (req.ReceiptMethod is null or VoucherMethodKind.PartyCredit)
            {
                if (!buyerPartyId.HasValue)
                    throw new InvalidOperationException("در فروش نسیه دارایی، انتخاب خریدار (طرف حساب) الزامی است.");
            }
            else if (!req.TreasuryAccountId.HasValue)
            {
                throw new InvalidOperationException("برای دریافت نقدی یا بانکی مبلغ فروش دارایی، انتخاب حساب صندوق/بانک الزامی است.");
            }
        }

        var nextNo = (db.FixedAssetDisposals.Max(d => (int?)d.DisposalNumber) ?? 0) + 1;
        var user = string.IsNullOrWhiteSpace(req.CreatedBy) ? "system" : req.CreatedBy.Trim();
        var now = DateTime.UtcNow;
        var desc = string.IsNullOrWhiteSpace(req.Description)
            ? $"خروج دارایی «{asset.Name}» ({FixedAssetLabels.DisposalReason(req.Reason)})"
            : req.Description.Trim();

        var disposal = new FixedAssetDisposal
        {
            DisposalNumber = nextNo,
            FixedAssetId = asset.Id,
            DisposalDate = req.DisposalDate,
            Quantity = req.Quantity,
            Reason = req.Reason,
            BookValue = bookValue,
            SaleAmount = saleAmount,
            GainOrLoss = gainOrLoss,
            BuyerPartyId = buyerPartyId,
            ReceiptMethod = req.Reason == AssetDisposalReason.Sale ? req.ReceiptMethod : null,
            TreasuryAccountId = req.TreasuryAccountId,
            ReferenceNumber = string.IsNullOrWhiteSpace(req.ReferenceNumber) ? null : BankHelper.NormalizeDigits(req.ReferenceNumber).Trim(),
            Description = desc,
            FiscalYearId = req.FiscalYearId,
            CreatedBy = user,
            CreatedAt = now,
        };
        db.FixedAssetDisposals.Add(disposal);
        db.SaveChanges();

        var journal = new List<AccountingEngine.JournalLine>();

        // Credit asset cost ledger
        journal.Add(new(asset.AssetGroup.LedgerAccountId, 0m, costRemoved,
            $"خروج دارایی #{nextNo} ({asset.Name}): {desc}",
            CustomerId: buyerCustId, SupplierId: buyerSupId, PartyId: buyerPartyId));

        // Debit accumulated depreciation if any
        if (deprRemoved > 0.01m)
        {
            var deprAccId = asset.AssetGroup.AccumulatedDepreciationAccountId
                ?? db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "1490").Id;
            journal.Add(new(deprAccId, deprRemoved, 0m,
                $"حذف استهلاک انباشته دارایی {asset.Name}"));
        }

        // Debit proceeds if sale
        BankTransaction? bt = null;
        if (saleAmount > 0.01m)
        {
            if (req.ReceiptMethod is VoucherMethodKind.Cash or VoucherMethodKind.BankTransfer or VoucherMethodKind.DepositSlip or VoucherMethodKind.Pos
                && req.TreasuryAccountId.HasValue)
            {
                var acc = db.TreasuryAccounts.FirstOrDefault(t => t.Id == req.TreasuryAccountId.Value)
                    ?? throw new InvalidOperationException("حساب صندوق/بانک دریافت وجه یافت نشد.");
                BankHelper.EnsureAccountActive(acc);
                journal.Add(new(acc.LedgerAccountId, saleAmount, 0m,
                    $"دریافت بابت فروش دارایی {asset.Name} ({acc.Name})",
                    CustomerId: buyerCustId, SupplierId: buyerSupId, PartyId: buyerPartyId));

                if (acc.Type == TreasuryAccountType.Bank)
                {
                    bt = new BankTransaction
                    {
                        TransactionNumber = BankHelper.NextBankTransactionNumber(db),
                        Date = req.DisposalDate,
                        TreasuryAccountId = acc.Id,
                        Type = buyerPartyId.HasValue ? BankTransactionType.PartyReceipt : BankTransactionType.Receipt,
                        Direction = BankTransactionDirection.In,
                        Amount = saleAmount,
                        ReferenceNumber = disposal.ReferenceNumber,
                        Description = $"فروش دارایی ثابت #{nextNo} - {asset.Name}",
                        PartyId = buyerPartyId,
                        CustomerId = buyerCustId,
                        SupplierId = buyerSupId,
                        FiscalYearId = req.FiscalYearId,
                        CreatedBy = user,
                        CreatedAt = now,
                    };
                    db.BankTransactions.Add(bt);
                }
            }
            else
            {
                journal.Add(new(buyerLedgerId, saleAmount, 0m,
                    $"مطالبه فروش نسیه دارایی {asset.Name} از {buyerName}",
                    CustomerId: buyerCustId, SupplierId: buyerSupId, PartyId: buyerPartyId));
            }
        }

        // Gain (4230) or Loss (5230)
        if (gainOrLoss > 0.01m)
        {
            var gainAcc = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "4230");
            journal.Add(new(gainAcc.Id, 0m, gainOrLoss, $"سود فروش دارایی {asset.Name} (#{nextNo})"));
        }
        else if (gainOrLoss < -0.01m)
        {
            var lossAcc = db.Accounts.First(a => a.FiscalYearId == req.FiscalYearId && a.Code == "5230");
            journal.Add(new(lossAcc.Id, Math.Abs(gainOrLoss), 0m, $"زیان خروج/اسقاط دارایی {asset.Name} (#{nextNo})"));
        }

        PostingGuards.EnsurePostingAccountsValid(db, req.FiscalYearId, journal);
        var doc = new AccountingEngine().CreateDocument(
            PostingGuards.NextDocNumber(db, req.FiscalYearId), req.DisposalDate,
            $"سند خروج دارایی ثابت #{nextNo} - {asset.Name}",
            req.FiscalYearId, journal, isAutomatic: true, "FixedAssetDisposal", disposal.Id);
        db.Documents.Add(doc);
        db.SaveChanges();

        disposal.AccountingDocumentId = doc.Id;
        if (bt is not null) bt.AccountingDocumentId = doc.Id;

        asset.RemainingQuantity = Math.Max(0m, asset.RemainingQuantity - req.Quantity);
        asset.Status = asset.RemainingQuantity <= 0.0001m
            ? FixedAssetStatus.Disposed
            : FixedAssetStatus.PartiallyDisposed;

        BankHelper.LogAudit(db, user, "FixedAssetDisposal.Create",
            $"خروج دارایی «{asset.Name}» ({FixedAssetLabels.DisposalReason(req.Reason)}) تعداد {req.Quantity}، سود/زیان: {PersianNumberHelper.FormatMoney(gainOrLoss)}");
        db.SaveChanges();
        tx.Commit();
        return disposal;
    }

    public void CancelDisposal(int disposalId, string reason, string username = "system")
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        var disposal = db.FixedAssetDisposals
            .Include(d => d.FixedAsset)
            .FirstOrDefault(d => d.Id == disposalId)
            ?? throw new InvalidOperationException("سند خروج دارایی یافت نشد.");
        if (disposal.IsCancelled)
            throw new InvalidOperationException("این سند خروج قبلاً ابطال شده است.");
        PostingGuards.EnsureFiscalYearOpen(db, disposal.FiscalYearId);

        var cleanReason = string.IsNullOrWhiteSpace(reason) ? "ابطال سند خروج دارایی" : reason.Trim();
        if (disposal.AccountingDocumentId.HasValue)
        {
            var origDoc = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == disposal.AccountingDocumentId.Value);
            if (origDoc is not null && origDoc.Status == DocumentStatus.Posted)
            {
                var revLines = origDoc.Lines
                    .Select(l => new AccountingEngine.JournalLine(
                        l.AccountId, l.Credit, l.Debit, $"برگشت: {l.Description}",
                        l.CustomerId, l.SupplierId, l.PartyId))
                    .ToList();
                var revDoc = new AccountingEngine().CreateDocument(
                    PostingGuards.NextDocNumber(db, disposal.FiscalYearId), DateTime.Today,
                    $"سند برگشتی خروج دارایی #{disposal.DisposalNumber} - {cleanReason}",
                    disposal.FiscalYearId, revLines, isAutomatic: true, "FixedAssetDisposalReversal", disposal.Id);
                db.Documents.Add(revDoc);
                origDoc.Status = DocumentStatus.Reversed;
                db.SaveChanges();

                foreach (var bt in db.BankTransactions.Where(t => t.AccountingDocumentId == origDoc.Id && !t.IsCancelled))
                {
                    bt.IsCancelled = true;
                    bt.CancelledAt = DateTime.UtcNow;
                    bt.CancelReason = cleanReason;
                }
            }
        }

        disposal.IsCancelled = true;
        disposal.CancelledAt = DateTime.UtcNow;
        disposal.CancelReason = cleanReason;

        var asset = disposal.FixedAsset;
        asset.RemainingQuantity = Math.Min(asset.Quantity, asset.RemainingQuantity + disposal.Quantity);
        asset.Status = asset.RemainingQuantity >= asset.Quantity - 0.0001m
            ? FixedAssetStatus.Active
            : FixedAssetStatus.PartiallyDisposed;

        BankHelper.LogAudit(db, username, "FixedAssetDisposal.Cancel", $"ابطال سند خروج دارایی #{disposal.DisposalNumber}: {cleanReason}");
        db.SaveChanges();
        tx.Commit();
    }
}

#endregion
