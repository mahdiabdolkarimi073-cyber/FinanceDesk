using Microsoft.EntityFrameworkCore;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;
using NovinAccounting.Infrastructure;

namespace NovinAccounting.Application;

public sealed record PartyPhoneInput(
    PartyPhoneType Type,
    string Number,
    string? Label = null,
    bool IsPrimary = false);

public sealed record PartyBankAccountInput(
    string BankName,
    string AccountNumber,
    string? Iban = null,
    string? CardNumber = null,
    string? AccountHolderName = null,
    bool IsPrimary = false);

public sealed class PartySaveInput
{
    public int? Id { get; set; }
    public string Code { get; set; } = "";
    public PartyType Type { get; set; } = PartyType.Individual;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyName { get; set; }
    public string? NationalId { get; set; }
    public string? EconomicCode { get; set; }
    public bool IsCustomer { get; set; } = true;
    public bool IsSupplier { get; set; }
    public bool IsSeller { get; set; }
    public int? PartyGroupId { get; set; }
    public bool IsActive { get; set; } = true;
    public decimal OpeningBalance { get; set; }
    public PartyBalanceNature OpeningBalanceNature { get; set; } = PartyBalanceNature.Debit;
    public decimal CreditLimit { get; set; }
    public CreditLimitBehavior CreditLimitBehavior { get; set; } = CreditLimitBehavior.Warn;
    public bool AllowCheckReceipt { get; set; } = true;
    public string? Email { get; set; }
    public PartyGender Gender { get; set; } = PartyGender.Unspecified;
    public DateTime? BirthDate { get; set; }
    public DateTime? MarriageDate { get; set; }
    public string? Address { get; set; }
    public string? Province { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? Notes { get; set; }
    public List<PartyPhoneInput> Phones { get; set; } = new();
    public List<PartyBankAccountInput> BankAccounts { get; set; } = new();
}

public sealed class PartyGroupRow
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsActive { get; set; }
    public int MemberCount { get; set; }
}

public sealed class PartyBalanceSummary
{
    public decimal DebitTotal { get; set; }
    public decimal CreditTotal { get; set; }
    /// <summary>Positive = debtor (بدهکار), negative = creditor (بستانکار).</summary>
    public decimal NetBalance => DebitTotal - CreditTotal;
    public decimal DebitBalance => NetBalance > 0m ? NetBalance : 0m;
    public decimal CreditBalance => NetBalance < 0m ? -NetBalance : 0m;
    public string BalanceStatusLabel => NetBalance > 0m ? "بدهکار" : (NetBalance < 0m ? "بستانکار" : "تسویه");
    public string FormattedSummary => NetBalance == 0m
        ? "۰ (تسویه)"
        : $"{PersianNumberHelper.FormatMoney(Math.Abs(NetBalance))} ({BalanceStatusLabel})";
}

public sealed class PartyListRow
{
    public required Party Party { get; init; }
    public int? LinkedCustomerId { get; init; }
    public int? LinkedSupplierId { get; init; }
    public string GroupName { get; init; } = "—";
    public string RolesLabel { get; init; } = "";
    public string PrimaryPhone { get; init; } = "—";
    public decimal DebitBalance { get; init; }
    public decimal CreditBalance { get; init; }
    public decimal NetBalance { get; init; }
    public string BalanceText { get; init; } = "۰ (تسویه)";
    public string BalanceStatusLabel { get; init; } = "تسویه";
    public string StatusLabel => Party.IsActive ? "فعال" : "غیرفعال";
    public bool HasFinancialActivity { get; init; }
}

public sealed class PartyTurnoverRow
{
    public DateTime Date { get; init; }
    public int DocumentNumber { get; init; }
    public string TransactionKind { get; init; } = "سند حسابداری";
    public string AccountCode { get; init; } = "";
    public string AccountName { get; init; } = "";
    public string Description { get; init; } = "";
    public decimal Debit { get; init; }
    public decimal Credit { get; init; }
    public decimal RunningBalance { get; init; }
    public string? ReferenceType { get; init; }
    public int? ReferenceId { get; init; }
}

public sealed class PartyPaymentRecordRow
{
    public DateTime Date { get; init; }
    public string Kind { get; init; } = "";
    public string Number { get; init; } = "";
    public string AccountOrBank { get; init; } = "";
    public decimal Amount { get; init; }
    public string Description { get; init; } = "";
    public string StatusLabel { get; init; } = "";
}

public sealed class PartyHistorySummary
{
    public required Party Party { get; init; }
    public required PartyBalanceSummary Balance { get; init; }
    public List<PartyTurnoverRow> Turnover { get; init; } = new();
    public List<SalesInvoice> SalesInvoices { get; init; } = new();
    public List<PurchaseInvoice> PurchaseInvoices { get; init; } = new();
    public List<SalesReturn> SalesReturns { get; init; } = new();
    public List<PurchaseReturn> PurchaseReturns { get; init; } = new();
    public List<Check> Checks { get; init; } = new();
    public List<PartyPaymentRecordRow> PaymentsAndReceipts { get; init; } = new();
}

public sealed record CreditLimitCheckResult(
    bool IsExceeded,
    CreditLimitBehavior Behavior,
    decimal CreditLimit,
    decimal CurrentBalance,
    decimal NewCreditAmount,
    decimal ProjectedBalance,
    string Message);

public class PartyGroupService
{
    private readonly string _dbPath;
    public PartyGroupService(string dbPath) => _dbPath = dbPath;

    public List<PartyGroup> GetGroups()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.PartyGroups.OrderBy(g => g.Code).ThenBy(g => g.Name).ToList();
    }

    public List<PartyGroupRow> GetGroupsWithCounts(string? search = null, bool? isActive = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var query = db.PartyGroups.AsQueryable();
        if (isActive.HasValue)
            query = query.Where(g => g.IsActive == isActive.Value);

        var groups = query.OrderBy(g => g.Code).ThenBy(g => g.Name).ToList();
        var counts = db.Parties
            .Where(p => p.PartyGroupId != null)
            .Select(p => p.PartyGroupId!.Value)
            .ToList()
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        var q = InputValidation.NormalizeDigits(search).Trim();
        return groups
            .Where(g => string.IsNullOrEmpty(q)
                || g.Code.Contains(q, StringComparison.OrdinalIgnoreCase)
                || g.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (g.Description?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
            .Select(g => new PartyGroupRow
            {
                Id = g.Id,
                Code = g.Code,
                Name = g.Name,
                Description = g.Description ?? "",
                IsActive = g.IsActive,
                MemberCount = counts.TryGetValue(g.Id, out var c) ? c : 0,
            })
            .ToList();
    }

    public string GenerateNextCode()
    {
        using var db = new NovinDbContext(_dbPath);
        var codes = db.PartyGroups.Select(g => g.Code).ToList();
        var maxNum = 0;
        foreach (var c in codes)
        {
            var digits = new string(c.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var n) && n > maxNum)
                maxNum = n;
        }
        var next = maxNum + 1;
        while (codes.Any(c => string.Equals(c, $"G-{next:00}", StringComparison.OrdinalIgnoreCase)))
            next++;
        return $"G-{next:00}";
    }

    public PartyGroup SaveGroup(int? id, string code, string name, string? description, bool isActive = true)
    {
        code = InputValidation.NormalizeDigits(code).Trim();
        name = (name ?? "").Trim();
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("کد گروه طرف حساب الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("نام گروه طرف حساب الزامی است.");

        using var db = new NovinDbContext(_dbPath);
        if (db.PartyGroups.Any(g => g.Code == code && (!id.HasValue || g.Id != id.Value)))
            throw new InvalidOperationException("کد گروه طرف حساب تکراری است.");

        PartyGroup entity;
        if (id.HasValue)
        {
            entity = db.PartyGroups.FirstOrDefault(g => g.Id == id.Value)
                ?? throw new InvalidOperationException("گروه طرف حساب یافت نشد.");
            entity.Code = code;
            entity.Name = name;
            entity.Description = description;
            entity.IsActive = isActive;
        }
        else
        {
            entity = new PartyGroup
            {
                Code = code,
                Name = name,
                Description = description,
                IsActive = isActive,
            };
            db.PartyGroups.Add(entity);
        }

        db.SaveChanges();
        return entity;
    }

    public void DeleteGroup(int groupId)
    {
        using var db = new NovinDbContext(_dbPath);
        var group = db.PartyGroups.FirstOrDefault(g => g.Id == groupId)
            ?? throw new InvalidOperationException("گروه طرف حساب یافت نشد.");
        var memberCount = db.Parties.Count(p => p.PartyGroupId == groupId);
        if (memberCount > 0)
            throw new InvalidOperationException($"این گروه دارای {PersianNumberHelper.ToPersianDigits(memberCount.ToString())} طرف حساب عضو است. ابتدا اعضا را به گروه دیگری منتقل یا از گروه خارج کنید.");

        db.PartyGroups.Remove(group);
        db.SaveChanges();
    }

    public List<Party> GetGroupMembers(int groupId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Parties
            .Include(p => p.Phones)
            .Where(p => p.PartyGroupId == groupId)
            .OrderBy(p => p.DisplayName)
            .ToList();
    }

    public int AddMembersToGroup(int groupId, IReadOnlyCollection<int> partyIds)
    {
        if (partyIds.Count == 0) return 0;
        using var db = new NovinDbContext(_dbPath);
        if (!db.PartyGroups.Any(g => g.Id == groupId))
            throw new InvalidOperationException("گروه مقصد یافت نشد.");
        var distinctIds = partyIds.Distinct().ToList();
        var parties = db.Parties.Where(p => distinctIds.Contains(p.Id)).ToList();
        foreach (var p in parties)
            p.PartyGroupId = groupId;
        db.SaveChanges();
        return parties.Count;
    }

    public int RemoveMembersFromGroup(IReadOnlyCollection<int> partyIds)
    {
        if (partyIds.Count == 0) return 0;
        using var db = new NovinDbContext(_dbPath);
        var distinctIds = partyIds.Distinct().ToList();
        var parties = db.Parties.Where(p => distinctIds.Contains(p.Id)).ToList();
        foreach (var p in parties)
            p.PartyGroupId = null;
        db.SaveChanges();
        return parties.Count;
    }

    public int MovePartiesToGroup(IReadOnlyCollection<int> partyIds, int? targetGroupId)
    {
        if (partyIds.Count == 0) return 0;
        using var db = new NovinDbContext(_dbPath);
        if (targetGroupId.HasValue && !db.PartyGroups.Any(g => g.Id == targetGroupId.Value))
            throw new InvalidOperationException("گروه مقصد یافت نشد.");
        var distinctIds = partyIds.Distinct().ToList();
        var parties = db.Parties.Where(p => distinctIds.Contains(p.Id)).ToList();
        foreach (var p in parties)
            p.PartyGroupId = targetGroupId;
        db.SaveChanges();
        return parties.Count;
    }
}

public class PartyService
{
    private readonly string _dbPath;
    public PartyService(string dbPath) => _dbPath = dbPath;

    public static string ComputeDisplayName(PartyType type, string? firstName, string? lastName, string? companyName)
    {
        if (type == PartyType.Legal)
            return (companyName ?? "").Trim();
        var combined = $"{(firstName ?? "").Trim()} {(lastName ?? "").Trim()}".Trim();
        return combined;
    }

    public static string BuildRolesLabel(bool isCustomer, bool isSupplier, bool isSeller)
    {
        var roles = new List<string>(3);
        if (isCustomer) roles.Add("مشتری");
        if (isSupplier) roles.Add("تأمین‌کننده");
        if (isSeller) roles.Add("فروشنده");
        return roles.Count > 0 ? string.Join("، ", roles) : "—";
    }

    private static string EnsureUniqueCode(HashSet<string> usedCodes, string preferredCode, string prefix)
    {
        var candidate = string.IsNullOrWhiteSpace(preferredCode) ? $"{prefix}1" : preferredCode.Trim();
        if (usedCodes.Add(candidate)) return candidate;

        var prefixed = $"{prefix}{candidate}";
        if (usedCodes.Add(prefixed)) return prefixed;

        var n = 2;
        while (true)
        {
            var next = $"{prefixed}-{n}";
            if (usedCodes.Add(next)) return next;
            n++;
        }
    }

    /// <summary>
    /// Idempotently backfills existing Customers and Suppliers into the unified Parties table
    /// without merging distinct people on code collision, and links DocumentLines.PartyId.
    /// Does not modify any historical amounts, accounts, or documents.
    /// </summary>
    public static void EnsureExistingPartiesSynced(NovinDbContext db)
    {
        var usedPartyCodes = db.Parties
            .Select(p => p.Code)
            .ToList()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var unlinkedCustomers = db.Customers.Where(c => c.PartyId == null).OrderBy(c => c.Id).ToList();
        var unlinkedSuppliers = db.Suppliers.Where(s => s.PartyId == null).OrderBy(s => s.Id).ToList();
        var changed = false;

        foreach (var c in unlinkedCustomers)
        {
            var code = EnsureUniqueCode(usedPartyCodes, c.Code, "C-");
            var party = new Party
            {
                Code = code,
                Type = PartyType.Individual,
                FirstName = null,
                LastName = c.Name,
                DisplayName = c.Name,
                EconomicCode = c.EconomicCode,
                IsCustomer = true,
                IsSupplier = false,
                IsSeller = false,
                IsActive = c.IsActive,
                CreditLimit = c.CreditLimit,
                CreditLimitBehavior = c.CreditLimitBehavior,
                AllowCheckReceipt = c.AllowCheckReceipt,
                Address = c.Address,
                CreatedAt = DateTime.UtcNow,
            };
            if (!string.IsNullOrWhiteSpace(c.Phone))
            {
                party.Phones.Add(new PartyPhone
                {
                    Type = c.Phone.Trim().StartsWith("09", StringComparison.Ordinal) ? PartyPhoneType.Mobile : PartyPhoneType.Landline,
                    Number = c.Phone.Trim(),
                    Label = "شماره اصلی",
                    IsPrimary = true,
                });
            }
            db.Parties.Add(party);
            db.SaveChanges();
            c.PartyId = party.Id;
            changed = true;
        }

        foreach (var s in unlinkedSuppliers)
        {
            var code = EnsureUniqueCode(usedPartyCodes, s.Code, "S-");
            var party = new Party
            {
                Code = code,
                Type = PartyType.Legal,
                CompanyName = s.Name,
                DisplayName = s.Name,
                EconomicCode = s.EconomicCode,
                IsCustomer = false,
                IsSupplier = true,
                IsSeller = false,
                IsActive = s.IsActive,
                Address = s.Address,
                CreatedAt = DateTime.UtcNow,
            };
            if (!string.IsNullOrWhiteSpace(s.Phone))
            {
                party.Phones.Add(new PartyPhone
                {
                    Type = s.Phone.Trim().StartsWith("09", StringComparison.Ordinal) ? PartyPhoneType.Mobile : PartyPhoneType.Landline,
                    Number = s.Phone.Trim(),
                    Label = "شماره اصلی",
                    IsPrimary = true,
                });
            }
            db.Parties.Add(party);
            db.SaveChanges();
            s.PartyId = party.Id;
            changed = true;
        }

        if (changed)
            db.SaveChanges();

        var unlinkedLines = db.DocumentLines
            .Where(l => l.PartyId == null && (l.CustomerId != null || l.SupplierId != null))
            .ToList();
        if (unlinkedLines.Count > 0)
        {
            var custMap = db.Customers.Where(c => c.PartyId != null).ToDictionary(c => c.Id, c => c.PartyId!.Value);
            var suppMap = db.Suppliers.Where(s => s.PartyId != null).ToDictionary(s => s.Id, s => s.PartyId!.Value);
            var lineChanged = false;
            foreach (var line in unlinkedLines)
            {
                if (line.CustomerId.HasValue && custMap.TryGetValue(line.CustomerId.Value, out var cPartyId))
                {
                    line.PartyId = cPartyId;
                    lineChanged = true;
                }
                else if (line.SupplierId.HasValue && suppMap.TryGetValue(line.SupplierId.Value, out var sPartyId))
                {
                    line.PartyId = sPartyId;
                    lineChanged = true;
                }
            }
            if (lineChanged)
                db.SaveChanges();
        }
    }

    public string GenerateNextCode()
    {
        using var db = new NovinDbContext(_dbPath);
        var codes = db.Parties.Select(p => p.Code).ToList();
        var maxNum = 1000;
        foreach (var c in codes)
        {
            var digits = new string(c.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var n) && n > maxNum)
                maxNum = n;
        }
        var next = maxNum + 1;
        while (codes.Any(c => string.Equals(c, $"P-{next}", StringComparison.OrdinalIgnoreCase)))
            next++;
        return $"P-{next}";
    }

    public Party? GetById(int partyId)
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Parties
            .Include(p => p.PartyGroup)
            .Include(p => p.Phones)
            .Include(p => p.BankAccounts)
            .FirstOrDefault(p => p.Id == partyId);
    }

    public List<Party> GetActiveSellers()
    {
        using var db = new NovinDbContext(_dbPath);
        return db.Parties
            .Where(p => p.IsSeller && p.IsActive)
            .OrderBy(p => p.DisplayName)
            .ToList();
    }

    public List<PartyListRow> GetParties(
        string? search = null,
        string? roleFilter = null,
        int? groupId = null,
        bool? isActive = null)
    {
        using var db = new NovinDbContext(_dbPath);
        var query = db.Parties
            .Include(p => p.PartyGroup)
            .Include(p => p.Phones)
            .AsQueryable();

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);
        if (groupId.HasValue)
        {
            if (groupId.Value == -1)
                query = query.Where(p => p.PartyGroupId == null);
            else if (groupId.Value > 0)
                query = query.Where(p => p.PartyGroupId == groupId.Value);
        }
        if (roleFilter == "Customer") query = query.Where(p => p.IsCustomer);
        else if (roleFilter == "Supplier") query = query.Where(p => p.IsSupplier);
        else if (roleFilter == "Seller") query = query.Where(p => p.IsSeller);

        var parties = query.OrderBy(p => p.DisplayName).ThenBy(p => p.Code).ToList();

        var q = InputValidation.NormalizeDigits(search).Trim();
        if (!string.IsNullOrEmpty(q))
        {
            parties = parties.Where(p =>
                p.Code.Contains(q, StringComparison.OrdinalIgnoreCase)
                || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (p.NationalId?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || p.Phones.Any(ph => InputValidation.NormalizeDigits(ph.Number).Contains(q, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        if (parties.Count == 0) return new List<PartyListRow>();

        var customers = db.Customers.Where(c => c.PartyId != null)
            .Select(c => new { c.Id, PartyId = c.PartyId!.Value, c.ReceivableAccountId }).ToList();
        var suppliers = db.Suppliers.Where(s => s.PartyId != null)
            .Select(s => new { s.Id, PartyId = s.PartyId!.Value, s.PayableAccountId }).ToList();

        var customerByParty = customers.GroupBy(c => c.PartyId).ToDictionary(g => g.Key, g => g.First().Id);
        var supplierByParty = suppliers.GroupBy(s => s.PartyId).ToDictionary(g => g.Key, g => g.First().Id);
        var partyByCustomer = customers.ToDictionary(c => c.Id, c => c.PartyId);
        var partyBySupplier = suppliers.ToDictionary(s => s.Id, s => s.PartyId);

        var controlAccountIds = db.Accounts
            .Where(a => a.Code == "1210" || a.Code == "2111")
            .Select(a => a.Id)
            .ToHashSet();
        foreach (var c in customers) controlAccountIds.Add(c.ReceivableAccountId);
        foreach (var s in suppliers) controlAccountIds.Add(s.PayableAccountId);

        // Fetch posted/reversed lines with party linkage and deduplicate by line Id.
        var postedLines = db.DocumentLines
            .Where(l => (l.PartyId != null || l.CustomerId != null || l.SupplierId != null)
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .Select(l => new { l.Id, l.PartyId, l.CustomerId, l.SupplierId, l.AccountId, l.Debit, l.Credit })
            .ToList();

        var balanceByParty = new Dictionary<int, (decimal Debit, decimal Credit)>();
        var activePartyIds = new HashSet<int>();
        var seenLinePerParty = new HashSet<(int PartyId, int LineId)>();

        foreach (var l in postedLines)
        {
            int? resolvedPartyId = l.PartyId;
            if (!resolvedPartyId.HasValue && l.CustomerId.HasValue && partyByCustomer.TryGetValue(l.CustomerId.Value, out var cp))
                resolvedPartyId = cp;
            if (!resolvedPartyId.HasValue && l.SupplierId.HasValue && partyBySupplier.TryGetValue(l.SupplierId.Value, out var sp))
                resolvedPartyId = sp;

            if (!resolvedPartyId.HasValue) continue;
            var pid = resolvedPartyId.Value;
            if (!seenLinePerParty.Add((pid, l.Id))) continue;

            activePartyIds.Add(pid);
            if (!controlAccountIds.Contains(l.AccountId)) continue;

            balanceByParty.TryGetValue(pid, out var prev);
            balanceByParty[pid] = (prev.Debit + l.Debit, prev.Credit + l.Credit);
        }

        // Also mark parties with invoices/proformas/checks/receipts/payments as having activity (delete guard hint).
        foreach (var cid in db.SalesInvoices.Select(x => x.CustomerId).Distinct().ToList())
            if (partyByCustomer.TryGetValue(cid, out var pid)) activePartyIds.Add(pid);
        foreach (var spid in db.SalesInvoices.Where(x => x.SellerPartyId != null).Select(x => x.SellerPartyId!.Value).Distinct().ToList())
            activePartyIds.Add(spid);
        foreach (var sid in db.PurchaseInvoices.Select(x => x.SupplierId).Distinct().ToList())
            if (partyBySupplier.TryGetValue(sid, out var pid)) activePartyIds.Add(pid);
        foreach (var cid in db.SalesProformas.Select(x => x.CustomerId).Distinct().ToList())
            if (partyByCustomer.TryGetValue(cid, out var pid)) activePartyIds.Add(pid);
        foreach (var sid in db.PurchaseProformas.Select(x => x.SupplierId).Distinct().ToList())
            if (partyBySupplier.TryGetValue(sid, out var pid)) activePartyIds.Add(pid);
        foreach (var cid in db.SalesReturns.Select(x => x.CustomerId).Distinct().ToList())
            if (partyByCustomer.TryGetValue(cid, out var pid)) activePartyIds.Add(pid);
        foreach (var sid in db.PurchaseReturns.Select(x => x.SupplierId).Distinct().ToList())
            if (partyBySupplier.TryGetValue(sid, out var pid)) activePartyIds.Add(pid);
        foreach (var cid in db.Receipts.Where(x => x.CustomerId != null).Select(x => x.CustomerId!.Value).Distinct().ToList())
            if (partyByCustomer.TryGetValue(cid, out var pid)) activePartyIds.Add(pid);
        foreach (var sid in db.Receipts.Where(x => x.SupplierId != null).Select(x => x.SupplierId!.Value).Distinct().ToList())
            if (partyBySupplier.TryGetValue(sid, out var pid)) activePartyIds.Add(pid);
        foreach (var sid in db.Payments.Where(x => x.SupplierId != null).Select(x => x.SupplierId!.Value).Distinct().ToList())
            if (partyBySupplier.TryGetValue(sid, out var pid)) activePartyIds.Add(pid);
        foreach (var cid in db.Payments.Where(x => x.CustomerId != null).Select(x => x.CustomerId!.Value).Distinct().ToList())
            if (partyByCustomer.TryGetValue(cid, out var pid)) activePartyIds.Add(pid);
        foreach (var ch in db.Checks.Select(x => new { x.CustomerId, x.SupplierId }).ToList())
        {
            if (ch.CustomerId.HasValue && partyByCustomer.TryGetValue(ch.CustomerId.Value, out var cpid)) activePartyIds.Add(cpid);
            if (ch.SupplierId.HasValue && partyBySupplier.TryGetValue(ch.SupplierId.Value, out var spid)) activePartyIds.Add(spid);
        }

        return parties.Select(p =>
        {
            balanceByParty.TryGetValue(p.Id, out var totals);
            var summary = new PartyBalanceSummary { DebitTotal = totals.Debit, CreditTotal = totals.Credit };
            var primaryPhone = p.Phones.FirstOrDefault(ph => ph.IsPrimary)?.Number
                ?? p.Phones.FirstOrDefault()?.Number
                ?? "—";

            return new PartyListRow
            {
                Party = p,
                LinkedCustomerId = customerByParty.TryGetValue(p.Id, out var cid) ? cid : null,
                LinkedSupplierId = supplierByParty.TryGetValue(p.Id, out var sid) ? sid : null,
                GroupName = p.PartyGroup?.Name ?? "بدون گروه",
                RolesLabel = BuildRolesLabel(p.IsCustomer, p.IsSupplier, p.IsSeller),
                PrimaryPhone = primaryPhone,
                DebitBalance = summary.DebitBalance,
                CreditBalance = summary.CreditBalance,
                NetBalance = summary.NetBalance,
                BalanceText = summary.FormattedSummary,
                BalanceStatusLabel = summary.BalanceStatusLabel,
                HasFinancialActivity = activePartyIds.Contains(p.Id),
            };
        }).ToList();
    }

    public PartyBalanceSummary GetPartyBalance(int partyId)
    {
        using var db = new NovinDbContext(_dbPath);
        return ComputePartyBalance(db, partyId);
    }

    internal static PartyBalanceSummary ComputePartyBalance(NovinDbContext db, int partyId)
    {
        var customerIds = db.Customers.Where(c => c.PartyId == partyId).Select(c => c.Id).ToList();
        var supplierIds = db.Suppliers.Where(s => s.PartyId == partyId).Select(s => s.Id).ToList();
        var controlAccountIds = db.Accounts
            .Where(a => a.Code == "1210" || a.Code == "2111")
            .Select(a => a.Id)
            .ToHashSet();
        foreach (var id in db.Customers.Where(c => c.PartyId == partyId).Select(c => c.ReceivableAccountId).ToList())
            controlAccountIds.Add(id);
        foreach (var id in db.Suppliers.Where(s => s.PartyId == partyId).Select(s => s.PayableAccountId).ToList())
            controlAccountIds.Add(id);

        var lines = db.DocumentLines
            .Where(l => (l.PartyId == partyId
                         || (l.CustomerId != null && customerIds.Contains(l.CustomerId.Value))
                         || (l.SupplierId != null && supplierIds.Contains(l.SupplierId.Value)))
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .Select(l => new { l.Id, l.AccountId, l.Debit, l.Credit })
            .ToList()
            .DistinctBy(l => l.Id)
            .Where(l => controlAccountIds.Contains(l.AccountId))
            .ToList();

        return new PartyBalanceSummary
        {
            DebitTotal = lines.Sum(l => l.Debit),
            CreditTotal = lines.Sum(l => l.Credit),
        };
    }

    public Party SaveParty(int fiscalYearId, PartySaveInput input)
    {
        var code = InputValidation.NormalizeDigits(input.Code).Trim();
        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("کد طرف حساب الزامی است.");
        if (!input.IsCustomer && !input.IsSupplier && !input.IsSeller)
            throw new InvalidOperationException("حداقل یک نقش (مشتری، تأمین‌کننده یا فروشنده) باید انتخاب شود.");

        var firstName = string.IsNullOrWhiteSpace(input.FirstName) ? null : input.FirstName.Trim();
        var lastName = string.IsNullOrWhiteSpace(input.LastName) ? null : input.LastName.Trim();
        var companyName = string.IsNullOrWhiteSpace(input.CompanyName) ? null : input.CompanyName.Trim();
        var displayName = ComputeDisplayName(input.Type, firstName, lastName, companyName);

        if (input.Type == PartyType.Individual && string.IsNullOrWhiteSpace(displayName))
            throw new InvalidOperationException("برای شخص حقیقی، نام یا نام خانوادگی الزامی است.");
        if (input.Type == PartyType.Legal && string.IsNullOrWhiteSpace(companyName))
            throw new InvalidOperationException("برای شخص حقوقی، نام شرکت/سازمان الزامی است.");

        if (input.OpeningBalance < 0m)
            throw new InvalidOperationException("مبلغ مانده اولیه نمی‌تواند منفی باشد.");
        if (input.OpeningBalance > 0m && !input.IsCustomer && !input.IsSupplier)
            throw new InvalidOperationException("برای ثبت مانده اولیه، طرف حساب باید حداقل دارای نقش مشتری یا تأمین‌کننده باشد.");
        if (input.CreditLimit < 0m)
            throw new InvalidOperationException("سقف اعتبار نمی‌تواند منفی باشد.");

        var cleanPhones = input.Phones
            .Where(ph => !string.IsNullOrWhiteSpace(ph.Number))
            .Select(ph => new PartyPhoneInput(
                ph.Type,
                InputValidation.NormalizeDigits(ph.Number).Trim(),
                string.IsNullOrWhiteSpace(ph.Label) ? null : ph.Label.Trim(),
                ph.IsPrimary))
            .ToList();

        var cleanBanks = input.BankAccounts
            .Select(b => new PartyBankAccountInput(
                (b.BankName ?? "").Trim(),
                InputValidation.NormalizeDigits(b.AccountNumber).Trim(),
                string.IsNullOrWhiteSpace(b.Iban) ? null : InputValidation.NormalizeDigits(b.Iban).Trim(),
                string.IsNullOrWhiteSpace(b.CardNumber) ? null : InputValidation.NormalizeDigits(b.CardNumber).Trim(),
                string.IsNullOrWhiteSpace(b.AccountHolderName) ? null : b.AccountHolderName.Trim(),
                b.IsPrimary))
            .ToList();
        if (cleanBanks.Any(b => string.IsNullOrWhiteSpace(b.BankName) || string.IsNullOrWhiteSpace(b.AccountNumber)))
            throw new InvalidOperationException("برای هر حساب بانکی، نام بانک و شماره حساب الزامی است.");

        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();

        if (db.Parties.Any(p => p.Code == code && (!input.Id.HasValue || p.Id != input.Id.Value)))
            throw new InvalidOperationException("کد طرف حساب تکراری است.");
        if (input.PartyGroupId.HasValue && !db.PartyGroups.Any(g => g.Id == input.PartyGroupId.Value))
            throw new InvalidOperationException("گروه طرف حساب انتخاب‌شده یافت نشد.");

        Party party;
        var isNew = !input.Id.HasValue;
        decimal oldOpening = 0m;
        var oldNature = PartyBalanceNature.Debit;
        int? oldOpeningDocId = null;

        if (isNew)
        {
            party = new Party { CreatedAt = DateTime.UtcNow };
            db.Parties.Add(party);
        }
        else
        {
            party = db.Parties
                .Include(p => p.Phones)
                .Include(p => p.BankAccounts)
                .FirstOrDefault(p => p.Id == input.Id!.Value)
                ?? throw new InvalidOperationException("طرف حساب یافت نشد.");
            oldOpening = party.OpeningBalance;
            oldNature = party.OpeningBalanceNature;
            oldOpeningDocId = party.OpeningDocumentId;
        }

        party.Code = code;
        party.Type = input.Type;
        party.FirstName = input.Type == PartyType.Individual ? firstName : null;
        party.LastName = input.Type == PartyType.Individual ? lastName : null;
        party.CompanyName = input.Type == PartyType.Legal ? companyName : null;
        party.DisplayName = displayName;
        party.NationalId = string.IsNullOrWhiteSpace(input.NationalId) ? null : InputValidation.NormalizeDigits(input.NationalId).Trim();
        party.EconomicCode = string.IsNullOrWhiteSpace(input.EconomicCode) ? null : InputValidation.NormalizeDigits(input.EconomicCode).Trim();
        party.IsCustomer = input.IsCustomer;
        party.IsSupplier = input.IsSupplier;
        party.IsSeller = input.IsSeller;
        party.PartyGroupId = input.PartyGroupId;
        party.IsActive = input.IsActive;
        party.OpeningBalance = AccountingEngine.Round(input.OpeningBalance);
        party.OpeningBalanceNature = input.OpeningBalanceNature;
        party.CreditLimit = AccountingEngine.Round(input.CreditLimit);
        party.CreditLimitBehavior = input.CreditLimitBehavior;
        party.AllowCheckReceipt = input.AllowCheckReceipt;
        party.Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
        party.Gender = input.Gender;
        party.BirthDate = input.BirthDate?.Date;
        party.MarriageDate = input.MarriageDate?.Date;
        party.Address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim();
        party.Province = string.IsNullOrWhiteSpace(input.Province) ? null : input.Province.Trim();
        party.City = string.IsNullOrWhiteSpace(input.City) ? null : input.City.Trim();
        party.PostalCode = string.IsNullOrWhiteSpace(input.PostalCode) ? null : InputValidation.NormalizeDigits(input.PostalCode).Trim();
        party.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        if (!isNew)
        {
            db.PartyPhones.RemoveRange(party.Phones);
            party.Phones.Clear();
            db.PartyBankAccounts.RemoveRange(party.BankAccounts);
            party.BankAccounts.Clear();
        }

        if (cleanPhones.Count > 0 && !cleanPhones.Any(ph => ph.IsPrimary))
            cleanPhones[0] = cleanPhones[0] with { IsPrimary = true };
        var assignedPrimaryPhone = false;
        foreach (var ph in cleanPhones)
        {
            var isPrimary = ph.IsPrimary && !assignedPrimaryPhone;
            if (isPrimary) assignedPrimaryPhone = true;
            party.Phones.Add(new PartyPhone
            {
                Type = ph.Type,
                Number = ph.Number,
                Label = ph.Label,
                IsPrimary = isPrimary,
            });
        }

        if (cleanBanks.Count > 0 && !cleanBanks.Any(b => b.IsPrimary))
            cleanBanks[0] = cleanBanks[0] with { IsPrimary = true };
        var assignedPrimaryBank = false;
        foreach (var b in cleanBanks)
        {
            var isPrimary = b.IsPrimary && !assignedPrimaryBank;
            if (isPrimary) assignedPrimaryBank = true;
            party.BankAccounts.Add(new PartyBankAccount
            {
                BankName = b.BankName,
                AccountNumber = b.AccountNumber,
                Iban = b.Iban,
                CardNumber = b.CardNumber,
                AccountHolderName = b.AccountHolderName,
                IsPrimary = isPrimary,
            });
        }

        db.SaveChanges();

        var primaryPhoneNumber = party.Phones.FirstOrDefault(ph => ph.IsPrimary)?.Number
            ?? party.Phones.FirstOrDefault()?.Number;

        FiscalYearService.EnsureStandardAccounts(db, fiscalYearId);
        var arAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "1210");
        var apAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "2111");

        // Sync linked Customer role record without altering historical documents/invoices.
        var linkedCustomer = db.Customers.FirstOrDefault(c => c.PartyId == party.Id);
        if (party.IsCustomer)
        {
            if (linkedCustomer is null)
            {
                var usedCustCodes = db.Customers.Select(c => c.Code).ToList().ToHashSet(StringComparer.OrdinalIgnoreCase);
                linkedCustomer = new Customer
                {
                    Code = EnsureUniqueCode(usedCustCodes, party.Code, "C-"),
                    ReceivableAccountId = arAccount.Id,
                    PartyId = party.Id,
                };
                db.Customers.Add(linkedCustomer);
            }
            linkedCustomer.Name = party.DisplayName;
            linkedCustomer.Phone = primaryPhoneNumber;
            linkedCustomer.Address = party.Address;
            linkedCustomer.EconomicCode = party.EconomicCode;
            linkedCustomer.CreditLimit = party.CreditLimit;
            linkedCustomer.CreditLimitBehavior = party.CreditLimitBehavior;
            linkedCustomer.AllowCheckReceipt = party.AllowCheckReceipt;
            linkedCustomer.IsActive = party.IsActive;
        }
        else if (linkedCustomer is not null)
        {
            linkedCustomer.IsActive = false;
        }

        // Sync linked Supplier role record without altering historical documents/invoices.
        var linkedSupplier = db.Suppliers.FirstOrDefault(s => s.PartyId == party.Id);
        if (party.IsSupplier)
        {
            if (linkedSupplier is null)
            {
                var usedSuppCodes = db.Suppliers.Select(s => s.Code).ToList().ToHashSet(StringComparer.OrdinalIgnoreCase);
                linkedSupplier = new Supplier
                {
                    Code = EnsureUniqueCode(usedSuppCodes, party.Code, "S-"),
                    PayableAccountId = apAccount.Id,
                    PartyId = party.Id,
                };
                db.Suppliers.Add(linkedSupplier);
            }
            linkedSupplier.Name = party.DisplayName;
            linkedSupplier.Phone = primaryPhoneNumber;
            linkedSupplier.Address = party.Address;
            linkedSupplier.EconomicCode = party.EconomicCode;
            linkedSupplier.IsActive = party.IsActive;
        }
        else if (linkedSupplier is not null)
        {
            linkedSupplier.IsActive = false;
        }

        db.SaveChanges();

        // Post / reverse-and-repost real balanced opening balance document.
        var openingChanged = isNew
            ? party.OpeningBalance > 0m
            : (oldOpening != party.OpeningBalance || oldNature != party.OpeningBalanceNature);

        if (openingChanged)
        {
            var fy = PostingGuards.EnsureFiscalYearOpen(db, fiscalYearId);
            var engine = new AccountingEngine();

            if (!isNew && oldOpeningDocId.HasValue)
            {
                var prevDoc = db.Documents.Include(d => d.Lines).FirstOrDefault(d => d.Id == oldOpeningDocId.Value);
                if (prevDoc is not null
                    && prevDoc.Status == DocumentStatus.Posted
                    && !db.Documents.Any(d => d.ReversalOfDocumentId == prevDoc.Id))
                {
                    var revNum = PostingGuards.NextDocNumber(db, prevDoc.FiscalYearId);
                    var reversal = engine.CreateReversal(prevDoc, revNum, DateTime.Today);
                    prevDoc.Status = DocumentStatus.Reversed;
                    db.Documents.Add(reversal);
                    db.SaveChanges();
                }
                party.OpeningDocumentId = null;
            }

            if (party.OpeningBalance > 0m)
            {
                var capitalAccount = db.Accounts.First(a => a.FiscalYearId == fiscalYearId && a.Code == "3100");
                int controlAccountId;
                int? custIdForLine = null;
                int? suppIdForLine = null;
                if (party.IsCustomer && linkedCustomer is not null)
                {
                    controlAccountId = db.Accounts
                        .Where(a => a.Id == linkedCustomer.ReceivableAccountId && a.FiscalYearId == fiscalYearId)
                        .Select(a => a.Id)
                        .FirstOrDefault();
                    if (controlAccountId == 0) controlAccountId = arAccount.Id;
                    custIdForLine = linkedCustomer.Id;
                }
                else
                {
                    controlAccountId = linkedSupplier is not null
                        ? db.Accounts
                            .Where(a => a.Id == linkedSupplier.PayableAccountId && a.FiscalYearId == fiscalYearId)
                            .Select(a => a.Id)
                            .FirstOrDefault()
                        : 0;
                    if (controlAccountId == 0) controlAccountId = apAccount.Id;
                    suppIdForLine = linkedSupplier?.Id;
                }

                var natureText = party.OpeningBalanceNature == PartyBalanceNature.Debit ? "بدهکار" : "بستانکار";
                var lineDesc = $"مانده اولیه ({natureText}) - {party.DisplayName}";
                var journal = party.OpeningBalanceNature == PartyBalanceNature.Debit
                    ? new List<AccountingEngine.JournalLine>
                    {
                        new(controlAccountId, party.OpeningBalance, 0m, lineDesc, custIdForLine, suppIdForLine, party.Id),
                        new(capitalAccount.Id, 0m, party.OpeningBalance, $"سرمایه اول دوره - {party.DisplayName}"),
                    }
                    : new List<AccountingEngine.JournalLine>
                    {
                        new(capitalAccount.Id, party.OpeningBalance, 0m, $"سرمایه اول دوره - {party.DisplayName}"),
                        new(controlAccountId, 0m, party.OpeningBalance, lineDesc, custIdForLine, suppIdForLine, party.Id),
                    };

                PostingGuards.EnsurePostingAccountsValid(db, fiscalYearId, journal);
                var docNum = PostingGuards.NextDocNumber(db, fiscalYearId);
                var openDate = fy.StartDate;
                var openDoc = engine.CreateDocument(
                    docNum, openDate, $"سند افتتاحیه طرف حساب - {party.DisplayName}",
                    fiscalYearId, journal, isAutomatic: true,
                    referenceType: "PartyOpening", referenceId: party.Id);
                db.Documents.Add(openDoc);
                db.SaveChanges();
                party.OpeningDocumentId = openDoc.Id;
            }

            db.SaveChanges();
        }

        tx.Commit();
        return party;
    }

    public void SetActive(int partyId, bool isActive)
    {
        using var db = new NovinDbContext(_dbPath);
        var party = db.Parties.FirstOrDefault(p => p.Id == partyId)
            ?? throw new InvalidOperationException("طرف حساب یافت نشد.");
        party.IsActive = isActive;

        foreach (var c in db.Customers.Where(c => c.PartyId == partyId).ToList())
            c.IsActive = isActive && party.IsCustomer;
        foreach (var s in db.Suppliers.Where(s => s.PartyId == partyId).ToList())
            s.IsActive = isActive && party.IsSupplier;

        db.SaveChanges();
    }

    public void DeleteParty(int partyId)
    {
        using var db = new NovinDbContext(_dbPath);
        using var tx = db.Database.BeginTransaction();
        var party = db.Parties
            .Include(p => p.Phones)
            .Include(p => p.BankAccounts)
            .FirstOrDefault(p => p.Id == partyId)
            ?? throw new InvalidOperationException("طرف حساب یافت نشد.");

        var linkedCustomers = db.Customers.Where(c => c.PartyId == partyId).ToList();
        var linkedSuppliers = db.Suppliers.Where(s => s.PartyId == partyId).ToList();
        var customerIds = linkedCustomers.Select(c => c.Id).ToList();
        var supplierIds = linkedSuppliers.Select(s => s.Id).ToList();

        var hasActivity =
            db.DocumentLines.Any(l => l.PartyId == partyId
                || (l.CustomerId != null && customerIds.Contains(l.CustomerId.Value))
                || (l.SupplierId != null && supplierIds.Contains(l.SupplierId.Value)))
            || db.SalesInvoices.Any(i => i.SellerPartyId == partyId || customerIds.Contains(i.CustomerId))
            || db.PurchaseInvoices.Any(i => supplierIds.Contains(i.SupplierId))
            || db.SalesProformas.Any(i => customerIds.Contains(i.CustomerId))
            || db.PurchaseProformas.Any(i => supplierIds.Contains(i.SupplierId))
            || db.SalesReturns.Any(r => customerIds.Contains(r.CustomerId))
            || db.PurchaseReturns.Any(r => supplierIds.Contains(r.SupplierId))
            || db.Receipts.Any(r => (r.CustomerId != null && customerIds.Contains(r.CustomerId.Value))
                                 || (r.SupplierId != null && supplierIds.Contains(r.SupplierId.Value)))
            || db.Payments.Any(p => (p.SupplierId != null && supplierIds.Contains(p.SupplierId.Value))
                                 || (p.CustomerId != null && customerIds.Contains(p.CustomerId.Value)))
            || db.Checks.Any(c => (c.CustomerId != null && customerIds.Contains(c.CustomerId.Value))
                               || (c.SupplierId != null && supplierIds.Contains(c.SupplierId.Value)))
            || db.DiscountRuleCustomers.Any(d => customerIds.Contains(d.CustomerId));

        if (hasActivity)
            throw new InvalidOperationException("این طرف حساب دارای گردش مالی یا سوابق ثبت‌شده است و امکان حذف آن وجود ندارد. می‌توانید وضعیت آن را به «غیرفعال» تغییر دهید.");

        if (linkedCustomers.Count > 0) db.Customers.RemoveRange(linkedCustomers);
        if (linkedSuppliers.Count > 0) db.Suppliers.RemoveRange(linkedSuppliers);
        db.Parties.Remove(party);
        db.SaveChanges();
        tx.Commit();
    }

    public CreditLimitCheckResult CheckCustomerCreditStatus(int customerId, decimal newCreditAmount)
    {
        using var db = new NovinDbContext(_dbPath);
        return CheckCustomerCreditStatusCore(db, customerId, newCreditAmount);
    }

    internal static CreditLimitCheckResult CheckCustomerCreditStatusCore(
        NovinDbContext db, int customerId, decimal newCreditAmount)
    {
        var customer = db.Customers.FirstOrDefault(c => c.Id == customerId)
            ?? throw new InvalidOperationException("مشتری انتخاب‌شده یافت نشد.");

        var creditLimit = customer.CreditLimit;
        var behavior = customer.CreditLimitBehavior;
        if (customer.PartyId.HasValue)
        {
            var party = db.Parties.FirstOrDefault(p => p.Id == customer.PartyId.Value);
            if (party is not null)
            {
                creditLimit = party.CreditLimit;
                behavior = party.CreditLimitBehavior;
            }
        }

        decimal currentBalance;
        if (customer.PartyId.HasValue)
        {
            currentBalance = ComputePartyBalance(db, customer.PartyId.Value).NetBalance;
        }
        else
        {
            currentBalance = db.DocumentLines
                .Where(l => l.CustomerId == customerId
                            && l.AccountId == customer.ReceivableAccountId
                            && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
                .Select(l => new { l.Debit, l.Credit })
                .ToList()
                .Sum(l => l.Debit - l.Credit);
        }

        var projected = currentBalance + newCreditAmount;
        var exceeded = creditLimit > 0m && newCreditAmount > 0m && projected > creditLimit;
        var msg = exceeded
            ? $"مبلغ نسیه جدید باعث عبور مانده مشتری «{customer.Name}» ({PersianNumberHelper.FormatMoneyRial(projected)}) از سقف اعتبار مجاز ({PersianNumberHelper.FormatMoneyRial(creditLimit)}) می‌شود."
            : "";

        return new CreditLimitCheckResult(exceeded, behavior, creditLimit, currentBalance, newCreditAmount, projected, msg);
    }

    public PartyHistorySummary GetPartyHistory(int partyId)
    {
        using var db = new NovinDbContext(_dbPath);
        var party = db.Parties
            .Include(p => p.PartyGroup)
            .Include(p => p.Phones)
            .Include(p => p.BankAccounts)
            .FirstOrDefault(p => p.Id == partyId)
            ?? throw new InvalidOperationException("طرف حساب یافت نشد.");

        var customerIds = db.Customers.Where(c => c.PartyId == partyId).Select(c => c.Id).ToList();
        var supplierIds = db.Suppliers.Where(s => s.PartyId == partyId).Select(s => s.Id).ToList();
        var balance = ComputePartyBalance(db, partyId);

        var lines = db.DocumentLines
            .Include(l => l.Document)
            .Include(l => l.Account)
            .Where(l => (l.PartyId == partyId
                         || (l.CustomerId != null && customerIds.Contains(l.CustomerId.Value))
                         || (l.SupplierId != null && supplierIds.Contains(l.SupplierId.Value)))
                        && (l.Document.Status == DocumentStatus.Posted || l.Document.Status == DocumentStatus.Reversed))
            .ToList()
            .DistinctBy(l => l.Id)
            .OrderBy(l => l.Document.Date)
            .ThenBy(l => l.Document.DocumentNumber)
            .ThenBy(l => l.Id)
            .ToList();

        var controlAccountIds = db.Accounts
            .Where(a => a.Code == "1210" || a.Code == "2111")
            .Select(a => a.Id)
            .ToHashSet();
        foreach (var id in db.Customers.Where(c => c.PartyId == partyId).Select(c => c.ReceivableAccountId).ToList())
            controlAccountIds.Add(id);
        foreach (var id in db.Suppliers.Where(s => s.PartyId == partyId).Select(s => s.PayableAccountId).ToList())
            controlAccountIds.Add(id);

        decimal running = 0m;
        var turnover = new List<PartyTurnoverRow>(lines.Count);
        foreach (var l in lines)
        {
            if (controlAccountIds.Contains(l.AccountId))
                running += l.Debit - l.Credit;
            var isReversal = l.Document.ReversalOfDocumentId.HasValue;
            var kind = l.Document.ReferenceType switch
            {
                "SalesInvoice" => isReversal ? "ابطال فاکتور فروش" : "فاکتور فروش",
                "PurchaseInvoice" => isReversal ? "ابطال فاکتور خرید" : "فاکتور خرید",
                "SalesReturn" => isReversal ? "ابطال برگشت از فروش" : "برگشت از فروش",
                "PurchaseReturn" => isReversal ? "ابطال برگشت از خرید" : "برگشت از خرید",
                "Receipt" => isReversal ? "ابطال دریافت" : "دریافت",
                "Payment" => isReversal ? "ابطال پرداخت" : "پرداخت",
                "Check" => isReversal ? "ابطال چک" : "چک",
                "PartyOpening" => isReversal ? "اصلاح افتتاحیه" : "مانده اول دوره",
                _ => isReversal ? "سند معکوس" : "سند حسابداری",
            };
            turnover.Add(new PartyTurnoverRow
            {
                Date = l.Document.Date,
                DocumentNumber = l.Document.DocumentNumber,
                TransactionKind = kind,
                AccountCode = l.Account.Code,
                AccountName = l.Account.Name,
                Description = l.Description,
                Debit = l.Debit,
                Credit = l.Credit,
                RunningBalance = running,
                ReferenceType = l.Document.ReferenceType,
                ReferenceId = l.Document.ReferenceId,
            });
        }

        var salesInvoices = db.SalesInvoices
            .Include(i => i.Lines)
            .Include(i => i.Customer)
            .Include(i => i.SellerParty)
            .Where(i => customerIds.Contains(i.CustomerId) || i.SellerPartyId == partyId)
            .OrderByDescending(i => i.Date)
            .ThenByDescending(i => i.InvoiceNumber)
            .ToList();

        var purchaseInvoices = db.PurchaseInvoices
            .Include(i => i.Lines)
            .Include(i => i.Supplier)
            .Where(i => supplierIds.Contains(i.SupplierId))
            .OrderByDescending(i => i.Date)
            .ThenByDescending(i => i.InvoiceNumber)
            .ToList();

        var salesReturns = db.SalesReturns
            .Include(r => r.Lines)
            .Include(r => r.Customer)
            .Include(r => r.SalesInvoice)
            .Where(r => customerIds.Contains(r.CustomerId))
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.ReturnNumber)
            .ToList();

        var purchaseReturns = db.PurchaseReturns
            .Include(r => r.Lines)
            .Include(r => r.Supplier)
            .Include(r => r.PurchaseInvoice)
            .Where(r => supplierIds.Contains(r.SupplierId))
            .OrderByDescending(r => r.Date)
            .ThenByDescending(r => r.ReturnNumber)
            .ToList();

        var checks = db.Checks
            .Include(c => c.TreasuryAccount)
            .Where(c => (c.CustomerId != null && customerIds.Contains(c.CustomerId.Value))
                        || (c.SupplierId != null && supplierIds.Contains(c.SupplierId.Value)))
            .OrderByDescending(c => c.DueDate)
            .ToList();

        var receipts = db.Receipts
            .Include(r => r.TreasuryAccount)
            .Where(r => (r.CustomerId != null && customerIds.Contains(r.CustomerId.Value))
                        || (r.SupplierId != null && supplierIds.Contains(r.SupplierId.Value)))
            .ToList();
        var payments = db.Payments
            .Include(p => p.TreasuryAccount)
            .Where(p => (p.SupplierId != null && supplierIds.Contains(p.SupplierId.Value))
                        || (p.CustomerId != null && customerIds.Contains(p.CustomerId.Value)))
            .ToList();

        var records = new List<PartyPaymentRecordRow>();
        foreach (var r in receipts)
        {
            var typeLabel = r.Type switch
            {
                ReceiptPaymentType.Cash => "نقدی",
                ReceiptPaymentType.Pos => "کارتخوان",
                ReceiptPaymentType.BankTransfer => "حواله بانکی",
                ReceiptPaymentType.Check => "چک",
                _ => "—",
            };
            records.Add(new PartyPaymentRecordRow
            {
                Date = r.Date,
                Kind = r.PurchaseReturnId.HasValue ? "استرداد برگشت خرید" : "دریافت",
                Number = PersianNumberHelper.ToPersianDigits(r.ReceiptNumber.ToString()),
                AccountOrBank = r.TreasuryAccount?.Name ?? "—",
                Amount = r.Amount,
                Description = r.Description,
                StatusLabel = r.IsCancelled ? $"{typeLabel} (باطل‌شده)" : typeLabel,
            });
        }
        foreach (var p in payments)
        {
            var typeLabel = p.Type switch
            {
                ReceiptPaymentType.Cash => "نقدی",
                ReceiptPaymentType.Pos => "کارتخوان",
                ReceiptPaymentType.BankTransfer => "حواله بانکی",
                ReceiptPaymentType.Check => "چک",
                _ => "—",
            };
            records.Add(new PartyPaymentRecordRow
            {
                Date = p.Date,
                Kind = p.SalesReturnId.HasValue ? "استرداد برگشت فروش" : "پرداخت",
                Number = PersianNumberHelper.ToPersianDigits(p.PaymentNumber.ToString()),
                AccountOrBank = p.TreasuryAccount?.Name ?? "—",
                Amount = p.Amount,
                Description = p.Description,
                StatusLabel = p.IsCancelled ? $"{typeLabel} (باطل‌شده)" : typeLabel,
            });
        }
        foreach (var c in checks)
        {
            records.Add(new PartyPaymentRecordRow
            {
                Date = c.DueDate,
                Kind = c.Type == CheckType.Received ? "چک دریافتی" : "چک پرداختنی",
                Number = c.CheckNumber,
                AccountOrBank = c.BankName ?? c.TreasuryAccount?.Name ?? "—",
                Amount = c.Amount,
                Description = c.Description ?? "",
                StatusLabel = c.Status switch
                {
                    CheckStatus.InHand => "در جریان / نزد صندوق",
                    CheckStatus.Deposited => "واگذارشده به بانک",
                    CheckStatus.Cleared => "وصول‌شده",
                    CheckStatus.Returned => "برگشتی",
                    CheckStatus.PassedToSupplier => "خرج‌شده",
                    CheckStatus.Cancelled => "باطل‌شده",
                    _ => "—",
                },
            });
        }

        return new PartyHistorySummary
        {
            Party = party,
            Balance = balance,
            Turnover = turnover,
            SalesInvoices = salesInvoices,
            PurchaseInvoices = purchaseInvoices,
            SalesReturns = salesReturns,
            PurchaseReturns = purchaseReturns,
            Checks = checks,
            PaymentsAndReceipts = records.OrderByDescending(x => x.Date).ToList(),
        };
    }
}
