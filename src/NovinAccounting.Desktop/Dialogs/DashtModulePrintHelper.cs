using System.Windows;
using NovinAccounting.Application;
using NovinAccounting.Domain.Entities;
using NovinAccounting.Domain.Services;

namespace NovinAccounting.Desktop.Dialogs;

public static class DashtModulePrintHelper
{
    public static void PrintExpenseSheet(Window owner, Company company, ExpenseSheetDetails details)
    {
        var e = details.Expense;
        var headers = new[] { "ردیف", "روش پرداخت", "حساب / بانک", "شماره پیگیری / چک", "سررسید", "توضیحات", "مبلغ (ریال)" };
        var rows = new List<IReadOnlyList<string>>();
        if (details.Lines.Count > 0)
        {
            var idx = 1;
            foreach (var l in details.Lines)
            {
                var acc = l.TreasuryAccountId.HasValue && details.AccountNames.TryGetValue(l.TreasuryAccountId.Value, out var an) ? an : "—";
                rows.Add(new[]
                {
                    PersianNumberHelper.ToPersianDigits(idx.ToString()),
                    VoucherLabels.Method(l.Method),
                    acc,
                    l.ReferenceNumber ?? "—",
                    l.DueDate.HasValue ? BankHelper.FormatJalali(l.DueDate.Value) : "—",
                    l.Description ?? "—",
                    PersianNumberHelper.FormatMoney(l.Amount),
                });
                idx++;
            }
        }
        else
        {
            rows.Add(new[]
            {
                "۱",
                "نقد / بانکی",
                e.TreasuryAccount?.Name ?? "—",
                e.ReferenceNumber ?? "—",
                "—",
                e.Description,
                PersianNumberHelper.FormatMoney(e.Amount),
            });
        }

        var subtitle = $"تاریخ: {BankHelper.FormatJalali(e.Date)} | نوع هزینه: {details.CategoryName} | طرف حساب: {details.PartyName} | وضعیت: {(e.IsCancelled ? "ابطال‌شده" : "تأییدشده")}"
                       + (details.DocumentNumber.HasValue ? $" | سند حسابداری: {PersianNumberHelper.ToPersianDigits(details.DocumentNumber.Value.ToString())}" : "");
        var footer = $"جمع کل صورت هزینه: {PersianNumberHelper.FormatMoneyRial(e.Amount)}"
                     + (string.IsNullOrWhiteSpace(e.Notes) ? "" : $"\nتوضیحات تکمیلی: {e.Notes}");
        BankPrintHelper.ShowTableReportPreview(owner, company,
            $"صورت هزینه شماره {PersianNumberHelper.ToPersianDigits(e.ExpenseNumber.ToString())}",
            subtitle, headers, rows, footer);
    }

    public static void PrintExpenseReport(Window owner, Company company, ExpenseReportResult report, string filterSummary)
    {
        var headers = new[] { "شماره", "تاریخ", "نوع هزینه", "طرف حساب", "حساب پرداخت", "روش‌ها", "وضعیت", "مبلغ (ریال)" };
        var rows = report.Rows.Select(r => (IReadOnlyList<string>)new[]
        {
            PersianNumberHelper.ToPersianDigits(r.Entity.ExpenseNumber.ToString()),
            BankHelper.FormatJalali(r.Entity.Date),
            r.CategoryName,
            r.PartyName,
            r.AccountSummary,
            r.MethodsSummary,
            r.StatusLabel,
            PersianNumberHelper.FormatMoney(r.Entity.Amount),
        }).ToList();

        var footer = $"تعداد کل: {PersianNumberHelper.ToPersianDigits(report.TotalCount.ToString())} | جمع کل هزینه‌ها: {PersianNumberHelper.FormatMoneyRial(report.TotalAmount)}";
        BankPrintHelper.ShowTableReportPreview(owner, company, "گزارش صورت هزینه‌ها", filterSummary, headers, rows, footer);
    }

    public static void PrintAccountOffset(Window owner, Company company, AccountOffsetDetails details)
    {
        var o = details.Offset;
        var headers = new[] { "ردیف", "طرف حساب", "جهت", "سند مبنا", "توضیحات", "مبلغ (ریال)" };
        var rows = details.Lines.Select((l, idx) =>
        {
            var pName = details.PartyNames.TryGetValue(l.PartyId, out var pn) ? pn : "—";
            var dir = l.Direction == OffsetDirection.Receivable ? "مطالبات / بستانکار تهاتر" : "بدهی / بدهکار تهاتر";
            var tgt = l.TargetType is not null && l.TargetId.HasValue
                ? $"{VoucherLabels.TargetTypeLabel(l.TargetType)} #{PersianNumberHelper.ToPersianDigits(l.TargetId.Value.ToString())}"
                : "تهاتر کلی مانده";
            return (IReadOnlyList<string>)new[]
            {
                PersianNumberHelper.ToPersianDigits((idx + 1).ToString()),
                pName, dir, tgt, l.Description ?? "—", PersianNumberHelper.FormatMoney(l.Amount),
            };
        }).ToList();

        if (rows.Count == 0)
        {
            rows.Add(new[] { "۱", details.FirstPartyName, "کاهش مطالبه (بستانکار)", "تهاتر کلی", o.Description, PersianNumberHelper.FormatMoney(o.Amount) });
            rows.Add(new[] { "۲", details.SecondPartyName, "کاهش بدهی (بدهکار)", "تهاتر کلی", o.Description, PersianNumberHelper.FormatMoney(o.Amount) });
        }

        var subtitle = $"تاریخ: {BankHelper.FormatJalali(o.Date)} | طرف اول: {details.FirstPartyName} | طرف دوم: {details.SecondPartyName} | وضعیت: {(o.IsCancelled ? "ابطال‌شده" : "تأییدشده")}"
                       + (details.DocumentNumber.HasValue ? $" | سند حسابداری: {PersianNumberHelper.ToPersianDigits(details.DocumentNumber.Value.ToString())}" : "");
        var footer = $"مبلغ کل تهاتر: {PersianNumberHelper.FormatMoneyRial(o.Amount)}";
        BankPrintHelper.ShowTableReportPreview(owner, company,
            $"سند تهاتر حساب شماره {PersianNumberHelper.ToPersianDigits(o.OffsetNumber.ToString())}",
            subtitle, headers, rows, footer);
    }

    public static void PrintCashierReport(Window owner, Company company, CashierReportResult report)
    {
        var headers = new[] { "تاریخ", "شماره سند", "نوع", "شرح", "ورودی / بدهکار", "خروجی / بستانکار", "مانده" };
        var rows = report.Turnover.Select(t => (IReadOnlyList<string>)new[]
        {
            BankHelper.FormatJalali(t.Date),
            PersianNumberHelper.ToPersianDigits(t.DocumentNumber.ToString()),
            t.KindLabel,
            t.Description,
            PersianNumberHelper.FormatMoney(t.Debit),
            PersianNumberHelper.FormatMoney(t.Credit),
            PersianNumberHelper.FormatMoney(t.RunningBalance),
        }).ToList();

        var s = report.Summary;
        var subtitle = $"صندوق‌دار: {s.Profile.DisplayName} | صندوق: {s.CashBoxName} | بازه: {BankHelper.FormatJalali(report.FromDate)} تا {BankHelper.FormatJalali(report.ToDate)}";
        var footer = $"مانده اول دوره: {PersianNumberHelper.FormatMoneyRial(s.OpeningBalance)} | کل ورودی: {PersianNumberHelper.FormatMoneyRial(s.PeriodReceipts)} | کل خروجی: {PersianNumberHelper.FormatMoneyRial(s.PeriodPayments)} | مانده فعلی / قابل تحویل: {PersianNumberHelper.FormatMoneyRial(s.CurrentBalance)}";
        BankPrintHelper.ShowTableReportPreview(owner, company, "گزارش گردش حساب صندوق‌دار", subtitle, headers, rows, footer);
    }

    public static void PrintCashierClose(Window owner, Company company, CashierCloseListRow row)
    {
        var r = row.Entity;
        var headers = new[] { "عنوان", "مقدار" };
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "شماره بستن حساب", PersianNumberHelper.ToPersianDigits(r.CloseNumber.ToString()) },
            new[] { "صندوق‌دار / صندوق", $"{row.CashierName} — {row.CashBoxName}" },
            new[] { "بازه دوره", $"{BankHelper.FormatJalali(r.PeriodFrom)} تا {BankHelper.FormatJalali(r.PeriodTo)}" },
            new[] { "تاریخ ثبت", BankHelper.FormatJalali(r.CloseDate) },
            new[] { "موجودی مورد انتظار سیستم", PersianNumberHelper.FormatMoneyRial(r.ExpectedCash) },
            new[] { "موجودی شمارش‌شده", PersianNumberHelper.FormatMoneyRial(r.CountedCash) },
            new[] { "اختلاف (شمارش − سیستم)", row.DifferenceStatusLabel },
            new[] { "علت مغایرت", r.DifferenceReason ?? "—" },
            new[] { "مبلغ تحویل به صندوق مرکزی", PersianNumberHelper.FormatMoneyRial(r.HandoverAmount) },
            new[] { "صندوق مرکزی مقصد", row.CentralCashBoxName },
            new[] { "شماره سند حسابداری مغایرت", row.DifferenceDocNumber.HasValue ? PersianNumberHelper.ToPersianDigits(row.DifferenceDocNumber.Value.ToString()) : "—" },
            new[] { "وضعیت", row.StatusLabel },
        };
        BankPrintHelper.ShowTableReportPreview(owner, company,
            $"رسید بستن حساب صندوق‌دار #{PersianNumberHelper.ToPersianDigits(r.CloseNumber.ToString())}",
            $"صندوق‌دار: {row.CashierName} | کاربر ثبت‌کننده: {r.CreatedBy}",
            headers, rows, $"امضای صندوق‌دار: ________________   امضای تحویل‌گیرنده / مدیر: ________________");
    }

    public static void PrintCheckList(Window owner, Company company, string title, IReadOnlyList<CheckOperationListRow> items)
    {
        var headers = new[] { "شماره چک", "صیاد", "نوع", "ماهیت", "طرف حساب", "بانک", "سررسید", "وضعیت", "مبلغ (ریال)" };
        var rows = items.Select(r => (IReadOnlyList<string>)new[]
        {
            PersianNumberHelper.ToPersianDigits(r.Check.CheckNumber),
            string.IsNullOrWhiteSpace(r.Check.SayadId) ? "—" : PersianNumberHelper.ToPersianDigits(r.Check.SayadId),
            r.TypeLabel,
            r.KindLabel,
            r.PartyName,
            r.Check.BankName ?? "—",
            BankHelper.FormatJalali(r.Check.DueDate),
            r.StatusLabel,
            PersianNumberHelper.FormatMoney(r.Check.Amount),
        }).ToList();
        var total = items.Sum(i => i.Check.Amount);
        BankPrintHelper.ShowTableReportPreview(owner, company, title,
            $"تاریخ چاپ: {BankHelper.FormatJalali(DateTime.Today)} | تعداد: {PersianNumberHelper.ToPersianDigits(items.Count.ToString())}",
            headers, rows, $"جمع کل مبالغ: {PersianNumberHelper.FormatMoneyRial(total)}");
    }

    public static void PrintFixedAssetEntry(Window owner, Company company, FixedAssetDetails details)
    {
        var a = details.Asset;
        var headers = new[] { "ردیف", "روش پرداخت", "حساب / بانک", "شماره پیگیری / چک", "توضیحات", "مبلغ (ریال)" };
        var rows = details.PaymentLines.Select((l, idx) =>
        {
            var acc = l.TreasuryAccountId.HasValue && details.AccountNames.TryGetValue(l.TreasuryAccountId.Value, out var an) ? an : "—";
            return (IReadOnlyList<string>)new[]
            {
                PersianNumberHelper.ToPersianDigits((idx + 1).ToString()),
                VoucherLabels.Method(l.Method), acc, l.ReferenceNumber ?? "—", l.Description ?? "—",
                PersianNumberHelper.FormatMoney(l.Amount),
            };
        }).ToList();
        if (rows.Count == 0)
            rows.Add(new[] { "۱", "نسیه (حساب فروشنده)", details.VendorName, "—", a.Notes ?? "—", PersianNumberHelper.FormatMoney(a.InitialValue) });

        var subtitle = $"کد: {a.Code} | نام: {a.Name} | گروه: {details.GroupName} | فروشنده: {details.VendorName} | تاریخ ورود: {BankHelper.FormatJalali(a.AcquisitionDate)}";
        var footer = $"تعداد: {a.Quantity:0.##} (باقی‌مانده: {a.RemainingQuantity:0.##}) | بهای واحد: {PersianNumberHelper.FormatMoneyRial(a.UnitCost)} | ارزش اولیه: {PersianNumberHelper.FormatMoneyRial(a.InitialValue)} | استهلاک انباشته: {PersianNumberHelper.FormatMoneyRial(a.AccumulatedDepreciation)}";
        BankPrintHelper.ShowTableReportPreview(owner, company,
            $"سند ورود دارایی ثابت #{PersianNumberHelper.ToPersianDigits(a.AssetNumber.ToString())}",
            subtitle, headers, rows, footer);
    }

    public static void PrintFixedAssetDisposal(Window owner, Company company, FixedAssetDisposalListRow row)
    {
        var d = row.Entity;
        var headers = new[] { "عنوان", "مقدار" };
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "شماره خروج", PersianNumberHelper.ToPersianDigits(d.DisposalNumber.ToString()) },
            new[] { "دارایی", $"{row.AssetCode} — {row.AssetName}" },
            new[] { "تاریخ خروج", BankHelper.FormatJalali(d.DisposalDate) },
            new[] { "علت خروج", row.ReasonLabel },
            new[] { "تعداد خروجی", d.Quantity.ToString("0.##") },
            new[] { "ارزش دفتری بخش خارج‌شده", PersianNumberHelper.FormatMoneyRial(d.BookValue) },
            new[] { "مبلغ فروش", PersianNumberHelper.FormatMoneyRial(d.SaleAmount) },
            new[] { "نتیجه (سود / زیان)", row.GainLossLabel },
            new[] { "خریدار / تحویل‌گیرنده", row.BuyerName },
            new[] { "شماره سند حسابداری", row.DocumentNumber.HasValue ? PersianNumberHelper.ToPersianDigits(row.DocumentNumber.Value.ToString()) : "—" },
            new[] { "شرح", d.Description },
            new[] { "وضعیت", row.StatusLabel },
        };
        BankPrintHelper.ShowTableReportPreview(owner, company,
            $"سند خروج دارایی ثابت #{PersianNumberHelper.ToPersianDigits(d.DisposalNumber.ToString())}",
            $"تاریخ چاپ: {BankHelper.FormatJalali(DateTime.Today)}", headers, rows, null);
    }
}
