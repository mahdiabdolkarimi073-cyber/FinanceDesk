namespace NovinAccounting.Domain.Entities;

public abstract class BaseEntity
{
    public int Id { get; set; }
}

public class Company : BaseEntity
{
    public string Name { get; set; } = "";
    public string? EconomicCode { get; set; }
    public string? NationalId { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public decimal Capital { get; set; }
    public bool IsConfigured { get; set; }
}

public class FiscalYear : BaseEntity
{
    public string Title { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; }
    public bool IsDefault { get; set; }

    // Additive multi-fiscal-year lifecycle, audit, closing, and carry-forward metadata
    public string? Description { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedBy { get; set; }
    public string? CloseNote { get; set; }
    public bool CarryForwardCompleted { get; set; }
    public DateTime? CarryForwardAt { get; set; }
    public string? CarryForwardBy { get; set; }
    public int? CarryForwardDocumentId { get; set; }
    public int? SourceFiscalYearId { get; set; }
    public bool TemporaryAccountsClosed { get; set; }
    public int? ClosingDocumentId { get; set; }
    public DateTime? ReopenedAt { get; set; }
    public string? ReopenedBy { get; set; }
    public string? ReopenReason { get; set; }
    public DateTime? LastActivityAt { get; set; }
}

public class AccountingPeriod : BaseEntity
{
    public int FiscalYearId { get; set; }
    public FiscalYear FiscalYear { get; set; } = null!;
    public string Title { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; }
}

public enum AccountType
{
    Asset = 1,
    Liability = 2,
    Equity = 3,
    Revenue = 4,
    Expense = 5,
}

public class Account : BaseEntity
{
    public int? ParentId { get; set; }
    public Account? Parent { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public AccountType Type { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsGroup { get; set; }
    public int FiscalYearId { get; set; }
    public FiscalYear FiscalYear { get; set; } = null!;
    public decimal OpeningDebit { get; set; }
    public decimal OpeningCredit { get; set; }
    public List<AccountingDocumentLine> DocumentLines { get; set; } = new();
}

public enum DocumentStatus
{
    Draft = 0,
    Posted = 1,
    Reversed = 2,
}

public class AccountingDocument : BaseEntity
{
    public int DocumentNumber { get; set; }
    public DateTime Date { get; set; }
    public string Description { get; set; } = "";
    public DocumentStatus Status { get; set; }
    public bool IsAutomatic { get; set; }
    public string? ReferenceType { get; set; }
    public int? ReferenceId { get; set; }
    public int? ReversalOfDocumentId { get; set; }
    public AccountingDocument? ReversalOfDocument { get; set; }
    public int FiscalYearId { get; set; }
    public FiscalYear FiscalYear { get; set; } = null!;
    public List<AccountingDocumentLine> Lines { get; set; } = new();

    public decimal TotalDebit => Lines.Sum(l => l.Debit);
    public decimal TotalCredit => Lines.Sum(l => l.Credit);
    public bool IsBalanced => Lines.Count >= 2 && TotalDebit == TotalCredit;
}

public class AccountingDocumentLine : BaseEntity
{
    public int DocumentId { get; set; }
    public AccountingDocument Document { get; set; } = null!;
    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public string Description { get; set; } = "";
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
}

public class Customer : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? EconomicCode { get; set; }
    public decimal CreditLimit { get; set; }
    public CreditLimitBehavior CreditLimitBehavior { get; set; } = CreditLimitBehavior.Warn;
    public bool AllowCheckReceipt { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public int ReceivableAccountId { get; set; }
    public Account ReceivableAccount { get; set; } = null!;
    public List<SalesInvoice> Invoices { get; set; } = new();
}

public class Supplier : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? EconomicCode { get; set; }
    public bool IsActive { get; set; } = true;
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public int PayableAccountId { get; set; }
    public Account PayableAccount { get; set; } = null!;
    public List<PurchaseInvoice> Invoices { get; set; } = new();
}

public class ProductCategory : BaseEntity
{
    public string Name { get; set; } = "";
    public List<Product> Products { get; set; } = new();
}

public class Product : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Barcode { get; set; }
    public int? CategoryId { get; set; }
    public ProductCategory? Category { get; set; }
    public string UnitName { get; set; } = "عدد";
    public bool TrackInventory { get; set; } = true;
    public decimal SalesPrice { get; set; }
    public decimal LastPurchasePrice { get; set; }
    public decimal AverageCost { get; set; }
    public decimal MinimumStock { get; set; }
    public int InventoryAccountId { get; set; }
    public Account InventoryAccount { get; set; } = null!;
}

public enum InventoryMovementType
{
    Receipt = 1,
    Issue = 2,
}

public class InventoryMovement : BaseEntity
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public InventoryMovementType Type { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public DateTime Date { get; set; }
    public string Description { get; set; } = "";
    public string? ReferenceType { get; set; }
    public int? ReferenceId { get; set; }
}

public enum InvoiceType
{
    Cash = 1,
    Credit = 2,
    Mixed = 3,
}

public enum InvoiceStatus
{
    Draft = 0,
    Confirmed = 1,
    Cancelled = 2,
    Suspended = 3,
}

public enum SettlementMethod
{
    Cash = 1,
    Pos = 2,
    Check = 3,
    Credit = 4,
    BankTransfer = 5,
}

public class SalesInvoice : BaseEntity
{
    public int InvoiceNumber { get; set; }
    public DateTime Date { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public InvoiceType Type { get; set; }
    public InvoiceStatus Status { get; set; }
    public int CashAccountId { get; set; }
    public int FiscalYearId { get; set; }
    public int? SaleTypeId { get; set; }
    public SaleType? SaleType { get; set; }
    public int? SellerPartyId { get; set; }
    public Party? SellerParty { get; set; }
    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DutiesRate { get; set; }
    public decimal DutiesAmount { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal OtherCharges { get; set; }
    public string? Notes { get; set; }
    public int? AccountingDocumentId { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public decimal GrossSubTotal => Lines.Sum(l => l.GrossTotal);
    public decimal LineDiscountsTotal => Lines.Sum(l => l.DiscountAmount);
    public decimal SubTotalAfterLineDiscounts => Lines.Sum(l => l.LineTotal);
    public decimal TotalDiscount => LineDiscountsTotal + Discount;
    public decimal Total => SubTotalAfterLineDiscounts - Discount + TaxAmount + DutiesAmount + ShippingCost + OtherCharges;
    public decimal TotalCost => Lines.Sum(l => l.Quantity * l.UnitCost);
    public decimal EstimatedProfit => (SubTotalAfterLineDiscounts - Discount) - TotalCost;
    public List<SalesInvoiceLine> Lines { get; set; } = new();
    public List<SalesInvoiceSettlement> Settlements { get; set; } = new();
}

public class SalesInvoiceLine : BaseEntity
{
    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public int? AppliedDiscountRuleId { get; set; }
    public string? AppliedDiscountTitle { get; set; }
    public decimal UnitCost { get; set; }
    public decimal GrossTotal => Quantity * UnitPrice;
    public decimal LineTotal => GrossTotal - DiscountAmount;
    public decimal EstimatedProfit => LineTotal - (Quantity * UnitCost);
}

public class SalesInvoiceSettlement : BaseEntity
{
    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;
    public SettlementMethod Method { get; set; }
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? CheckId { get; set; }
    public Check? Check { get; set; }
    public string? CheckNumber { get; set; }
    public string? BankName { get; set; }
    public DateTime? CheckDueDate { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Description { get; set; }
    public int? PosTerminalId { get; set; }
    public int? PosTransactionId { get; set; }
}

public class PurchaseInvoice : BaseEntity
{
    public int InvoiceNumber { get; set; }
    public DateTime Date { get; set; }
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public InvoiceType Type { get; set; }
    public InvoiceStatus Status { get; set; }
    public int CashAccountId { get; set; }
    public int FiscalYearId { get; set; }
    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public string? SupplierInvoiceNumber { get; set; }
    public DateTime? SupplierInvoiceDate { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DutiesRate { get; set; }
    public decimal DutiesAmount { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal OtherCharges { get; set; }
    public string? Notes { get; set; }
    public int? AccountingDocumentId { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public decimal GrossSubTotal => Lines.Sum(l => l.GrossTotal);
    public decimal LineDiscountsTotal => Lines.Sum(l => l.DiscountAmount);
    public decimal SubTotalAfterLineDiscounts => Lines.Sum(l => l.LineTotal);
    public decimal TotalDiscount => LineDiscountsTotal + Discount;
    public decimal Total => SubTotalAfterLineDiscounts - Discount + TaxAmount + DutiesAmount + ShippingCost + OtherCharges;
    public List<PurchaseInvoiceLine> Lines { get; set; } = new();
    public List<PurchaseInvoiceSettlement> Settlements { get; set; } = new();
}

public class PurchaseInvoiceLine : BaseEntity
{
    public int PurchaseInvoiceId { get; set; }
    public PurchaseInvoice PurchaseInvoice { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal GrossTotal => Quantity * UnitPrice;
    public decimal LineTotal => GrossTotal - DiscountAmount;
}

public class PurchaseInvoiceSettlement : BaseEntity
{
    public int PurchaseInvoiceId { get; set; }
    public PurchaseInvoice PurchaseInvoice { get; set; } = null!;
    public SettlementMethod Method { get; set; }
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? CheckId { get; set; }
    public Check? Check { get; set; }
    public string? CheckNumber { get; set; }
    public string? BankName { get; set; }
    public DateTime? CheckDueDate { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Description { get; set; }
}

public enum ProformaStatus
{
    Draft = 0,
    Registered = 1,
    Expired = 2,
    Converted = 3,
    Cancelled = 4,
}

public class SalesProforma : BaseEntity
{
    public int ProformaNumber { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime ValidUntil { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int FiscalYearId { get; set; }
    public ProformaStatus Status { get; set; } = ProformaStatus.Registered;
    public decimal DiscountPercent { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal ShippingCost { get; set; }
    public string? Notes { get; set; }
    public int? ConvertedSalesInvoiceId { get; set; }
    public SalesInvoice? ConvertedSalesInvoice { get; set; }
    public DateTime? ConvertedAt { get; set; }
    public List<SalesProformaLine> Lines { get; set; } = new();

    public decimal GrossSubTotal => Lines.Sum(l => l.GrossTotal);
    public decimal LineDiscountsTotal => Lines.Sum(l => l.DiscountAmount);
    public decimal SubTotalAfterLineDiscounts => Lines.Sum(l => l.LineTotal);
    public decimal TotalDiscount => LineDiscountsTotal + Discount;
    public decimal Total => SubTotalAfterLineDiscounts - Discount + TaxAmount + ShippingCost;
}

public class SalesProformaLine : BaseEntity
{
    public int SalesProformaId { get; set; }
    public SalesProforma SalesProforma { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string ProductCodeSnapshot { get; set; } = "";
    public string ProductNameSnapshot { get; set; } = "";
    public string UnitNameSnapshot { get; set; } = "عدد";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? Description { get; set; }

    public decimal GrossTotal => Quantity * UnitPrice;
    public decimal LineTotal => GrossTotal - DiscountAmount;
}

public class PurchaseProforma : BaseEntity
{
    public int ProformaNumber { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime ValidUntil { get; set; }
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public int FiscalYearId { get; set; }
    public ProformaStatus Status { get; set; } = ProformaStatus.Registered;
    public decimal DiscountPercent { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal ShippingCost { get; set; }
    public string? Notes { get; set; }
    public int? ConvertedPurchaseInvoiceId { get; set; }
    public PurchaseInvoice? ConvertedPurchaseInvoice { get; set; }
    public DateTime? ConvertedAt { get; set; }
    public List<PurchaseProformaLine> Lines { get; set; } = new();

    public decimal GrossSubTotal => Lines.Sum(l => l.GrossTotal);
    public decimal LineDiscountsTotal => Lines.Sum(l => l.DiscountAmount);
    public decimal SubTotalAfterLineDiscounts => Lines.Sum(l => l.LineTotal);
    public decimal TotalDiscount => LineDiscountsTotal + Discount;
    public decimal Total => SubTotalAfterLineDiscounts - Discount + TaxAmount + ShippingCost;
}

public class PurchaseProformaLine : BaseEntity
{
    public int PurchaseProformaId { get; set; }
    public PurchaseProforma PurchaseProforma { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string ProductCodeSnapshot { get; set; } = "";
    public string ProductNameSnapshot { get; set; } = "";
    public string UnitNameSnapshot { get; set; } = "عدد";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? Description { get; set; }

    public decimal GrossTotal => Quantity * UnitPrice;
    public decimal LineTotal => GrossTotal - DiscountAmount;
}

public enum TreasuryAccountType
{
    Cash = 1,
    Bank = 2,
}

public class Bank : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? ShortName { get; set; }
    public string? Website { get; set; }
    public string? SupportPhone { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public List<TreasuryAccount> Accounts { get; set; } = new();
}

public class TreasuryAccount : BaseEntity
{
    public string Name { get; set; } = "";
    public TreasuryAccountType Type { get; set; }
    public int? BankId { get; set; }
    public Bank? Bank { get; set; }
    public string? BankName { get; set; }
    public string? AccountNumber { get; set; }
    public string? Iban { get; set; }
    public string? CardNumber { get; set; }
    public string? BranchName { get; set; }
    public string? AccountHolderName { get; set; }
    public string? Description { get; set; }
    public bool IsDefaultReceipt { get; set; }
    public bool IsDefaultPayment { get; set; }
    public bool IsCentralCashBox { get; set; }
    public decimal OpeningBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public int LedgerAccountId { get; set; }
    public Account LedgerAccount { get; set; } = null!;

    public List<Receipt> Receipts { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
}

public enum ReceiptPaymentType
{
    Cash = 1,
    BankTransfer = 2,
    Check = 3,
    Pos = 4,
}

public enum PaymentOperationCategory
{
    Payment = 1,
    Receipt = 2,
    Transfer = 3,
}

public enum PaymentAccountingNature
{
    Asset = 1,
    Expense = 2,
    Liability = 3,
    Income = 4,
    Transfer = 5,
}

public enum VoucherMethodKind
{
    Cash = 1,
    Check = 2,
    Pos = 3,
    DepositSlip = 4,
    BankTransfer = 5,
    PartyCredit = 6,
    Discount = 7,
    Other = 8,
}

public enum VoucherStatus
{
    Confirmed = 1,
    Cancelled = 2,
}

public class PaymentOperationType : BaseEntity
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public PaymentOperationCategory Category { get; set; }
    public PaymentAccountingNature Nature { get; set; }
    public bool IsExpense { get; set; }
    public bool IsAsset { get; set; }
    public int? LedgerAccountId { get; set; }
    public Account? LedgerAccount { get; set; }
    public int? DetailPartyId { get; set; }
    public Party? DetailParty { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Receipt : BaseEntity
{
    public int ReceiptNumber { get; set; }
    public DateTime Date { get; set; }
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public decimal Amount { get; set; }
    public ReceiptPaymentType Type { get; set; }
    public string Description { get; set; } = "";
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public int? SalesInvoiceId { get; set; }
    public SalesInvoice? SalesInvoice { get; set; }
    public int? PurchaseReturnId { get; set; }
    public Check? Check { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? AttachmentPath { get; set; }
    public int? PosTerminalId { get; set; }
    public int? PosTransactionId { get; set; }
    public bool IsCancelled { get; set; }
    public int FiscalYearId { get; set; }

    // Additive Dasht voucher fields
    public int? OperationTypeId { get; set; }
    public PaymentOperationType? OperationType { get; set; }
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public int? CounterpartyTreasuryAccountId { get; set; }
    public int? AccountingDocumentId { get; set; }
    public string? TransferGroupId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public List<ReceiptVoucherLine> Lines { get; set; } = new();
    public List<VoucherAllocation> Allocations { get; set; } = new();
}

public class Payment : BaseEntity
{
    public int PaymentNumber { get; set; }
    public DateTime Date { get; set; }
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public decimal Amount { get; set; }
    public ReceiptPaymentType Type { get; set; }
    public string Description { get; set; } = "";
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? PurchaseInvoiceId { get; set; }
    public PurchaseInvoice? PurchaseInvoice { get; set; }
    public int? SalesReturnId { get; set; }
    public Check? Check { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? AttachmentPath { get; set; }
    public bool IsCancelled { get; set; }
    public int FiscalYearId { get; set; }

    // Additive Dasht voucher fields
    public int? OperationTypeId { get; set; }
    public PaymentOperationType? OperationType { get; set; }
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal BankFeeAmount { get; set; }
    public int? CounterpartyTreasuryAccountId { get; set; }
    public int? AccountingDocumentId { get; set; }
    public string? TransferGroupId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public List<PaymentVoucherLine> Lines { get; set; } = new();
    public List<VoucherAllocation> Allocations { get; set; } = new();
}

public class ReceiptVoucherLine : BaseEntity
{
    public int ReceiptId { get; set; }
    public Receipt Receipt { get; set; } = null!;
    public VoucherMethodKind Method { get; set; }
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? CheckId { get; set; }
    public Check? Check { get; set; }
    public int? PosTerminalId { get; set; }
    public PosTerminal? PosTerminal { get; set; }
    public int? PosTransactionId { get; set; }
    public PosTransaction? PosTransaction { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? SlipNumber { get; set; }
    public DateTime? SlipDate { get; set; }
    public string? BankName { get; set; }
    public string? BranchName { get; set; }
    public string? AccountHolderName { get; set; }
    public DateTime? DueDate { get; set; }
    public string? Description { get; set; }
}

public class PaymentVoucherLine : BaseEntity
{
    public int PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;
    public VoucherMethodKind Method { get; set; }
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? CheckId { get; set; }
    public Check? Check { get; set; }
    public bool IsEndorsedCheck { get; set; }
    public string? ReferenceNumber { get; set; }
    public DateTime? TransferDate { get; set; }
    public string? BankName { get; set; }
    public string? BranchName { get; set; }
    public string? AccountHolderName { get; set; }
    public DateTime? DueDate { get; set; }
    public string? Description { get; set; }
}

public class VoucherAllocation : BaseEntity
{
    public int? ReceiptId { get; set; }
    public Receipt? Receipt { get; set; }
    public int? PaymentId { get; set; }
    public Payment? Payment { get; set; }
    public int? SalesInvoiceId { get; set; }
    public SalesInvoice? SalesInvoice { get; set; }
    public int? PurchaseInvoiceId { get; set; }
    public PurchaseInvoice? PurchaseInvoice { get; set; }
    public int? SalesReturnId { get; set; }
    public SalesReturn? SalesReturn { get; set; }
    public int? PurchaseReturnId { get; set; }
    public PurchaseReturn? PurchaseReturn { get; set; }
    public int? AccountOffsetId { get; set; }
    public decimal AllocatedAmount { get; set; }
    public string? Description { get; set; }
}

public enum CheckType
{
    Received = 1,
    Payable = 2,
}

public enum CheckKind
{
    Normal = 1,
    Guarantee = 2,
}

public enum CheckStatus
{
    InHand = 1,
    Deposited = 2,
    Cleared = 3,
    Returned = 4,
    PassedToSupplier = 5,
    Cancelled = 6,
    Protested = 7,
    ReturnedToGiver = 8,
}

public class Check : BaseEntity
{
    public CheckType Type { get; set; }
    public CheckKind CheckKind { get; set; } = CheckKind.Normal;
    public CheckStatus Status { get; set; }
    public string CheckNumber { get; set; } = "";
    public string? BankName { get; set; }
    public string? BranchName { get; set; }
    public string? AccountNumber { get; set; }
    public string? SayadId { get; set; }
    public string? AccountHolderName { get; set; }
    public decimal Amount { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime DueDate { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? ReceivableDocumentId { get; set; }
    public int? PaymentId { get; set; }
    public bool IsOpeningCheck { get; set; }
    public string? Description { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public int FiscalYearId { get; set; }

    public List<CheckStatusHistory> StatusHistory { get; set; } = new();
}

public enum BankTransactionType
{
    Receipt = 1,
    Payment = 2,
    CashDeposit = 3,
    CashWithdrawal = 4,
    TransferOut = 5,
    TransferIn = 6,
    ExpensePayment = 7,
    PartyReceipt = 8,
    PartyPayment = 9,
    CheckDeposit = 10,
    CheckClear = 11,
    CheckBounce = 12,
    CheckCash = 13,
    Reversal = 14,
    CheckProtest = 15,
    CheckReturnToParty = 16,
    ExpenseCheck = 17,
}

public enum BankTransactionDirection
{
    In = 1,
    Out = 2,
}

public class BankTransaction : BaseEntity
{
    public int TransactionNumber { get; set; }
    public DateTime Date { get; set; }
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public int? CounterpartyTreasuryAccountId { get; set; }
    public TreasuryAccount? CounterpartyTreasuryAccount { get; set; }
    public BankTransactionType Type { get; set; }
    public BankTransactionDirection Direction { get; set; }
    public decimal Amount { get; set; }
    public string? ReferenceNumber { get; set; }
    public string Description { get; set; } = "";
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public int? ExpenseCategoryId { get; set; }
    public ExpenseCategory? ExpenseCategory { get; set; }
    public string? AttachmentPath { get; set; }
    public int? AccountingDocumentId { get; set; }
    public int? RelatedTransactionId { get; set; }
    public int? ReceiptId { get; set; }
    public int? PaymentId { get; set; }
    public int? ExpenseId { get; set; }
    public int? CheckId { get; set; }
    public int? PosTerminalId { get; set; }
    public int? PosTransactionId { get; set; }
    public int FiscalYearId { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class CheckStatusHistory : BaseEntity
{
    public int CheckId { get; set; }
    public Check Check { get; set; } = null!;
    public DateTime Date { get; set; }
    public CheckStatus? FromStatus { get; set; }
    public CheckStatus ToStatus { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? AccountingDocumentId { get; set; }
    public string Description { get; set; } = "";
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public enum BankReconciliationStatus
{
    Unmatched = 1,
    Matched = 2,
    ReviewedDiscrepancy = 3,
}

public class BankReconciliationEntry : BaseEntity
{
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public DateTime StatementDate { get; set; }
    public decimal Amount { get; set; }
    public BankTransactionDirection Direction { get; set; }
    public string? ReferenceNumber { get; set; }
    public string Description { get; set; } = "";
    public int? MatchedBankTransactionId { get; set; }
    public BankTransaction? MatchedBankTransaction { get; set; }
    public int? MatchedDocumentLineId { get; set; }
    public BankReconciliationStatus Status { get; set; } = BankReconciliationStatus.Unmatched;
    public string? ReviewedNote { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ExpenseCategory : BaseEntity
{
    public string Name { get; set; } = "";
    public int LedgerAccountId { get; set; }
    public Account LedgerAccount { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
}

public class IncomeCategory : BaseEntity
{
    public string Name { get; set; } = "";
    public int LedgerAccountId { get; set; }
    public Account LedgerAccount { get; set; } = null!;
}

public class Expense : BaseEntity
{
    public int ExpenseNumber { get; set; }
    public DateTime Date { get; set; }
    public int CategoryId { get; set; }
    public ExpenseCategory Category { get; set; } = null!;
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public int FiscalYearId { get; set; }

    // Additive Dasht Expense Sheet (صورت هزینه) fields
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Notes { get; set; }
    public int? AccountingDocumentId { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }

    public List<ExpensePaymentLine> PaymentLines { get; set; } = new();
}

public class Income : BaseEntity
{
    public int IncomeNumber { get; set; }
    public DateTime Date { get; set; }
    public int CategoryId { get; set; }
    public IncomeCategory Category { get; set; } = null!;
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public int FiscalYearId { get; set; }
}

public class AppUser : BaseEntity
{
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsAdmin { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public class AuditLog : BaseEntity
{
    public DateTime Timestamp { get; set; }
    public string? Username { get; set; }
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
}

public class AppSettings : BaseEntity
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

public enum PriceChangeMethod
{
    IncreasePercent = 1,
    IncreaseAmount = 2,
    DecreasePercent = 3,
    DecreaseAmount = 4,
    FixedPrice = 5,
}

public enum PriceChangeBasis
{
    CurrentPrice = 1,
    BaseSalesPrice = 2,
}

public enum DiscountValueType
{
    Percent = 1,
    FixedAmount = 2,
}

public enum DiscountRuleKind
{
    Standard = 1,
    Tiered = 2,
    Conditional = 3,
    CustomerSpecific = 4,
}

public enum DiscountTierBasis
{
    Quantity = 1,
    LineAmount = 2,
}

public class SaleType : BaseEntity
{
    public int SlotNumber { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class ProductSalePrice : BaseEntity
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int SaleTypeId { get; set; }
    public SaleType SaleType { get; set; } = null!;
    public decimal Price { get; set; }
}

public class DiscountRule : BaseEntity
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public DiscountRuleKind Kind { get; set; } = DiscountRuleKind.Standard;
    public DiscountValueType ValueType { get; set; } = DiscountValueType.Percent;
    public decimal Value { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public int Priority { get; set; }
    public decimal MinQuantity { get; set; }
    public decimal MinLineAmount { get; set; }
    public decimal MinInvoiceAmount { get; set; }
    public DiscountTierBasis TierBasis { get; set; } = DiscountTierBasis.Quantity;
    public bool ApplyToBasePrice { get; set; } = true;
    public bool ApplyToAllSaleTypes { get; set; } = true;
    public bool ApplyToAllCustomers { get; set; } = true;
    public string? Notes { get; set; }

    public List<DiscountRuleTier> Tiers { get; set; } = new();
    public List<DiscountRuleProduct> Products { get; set; } = new();
    public List<DiscountRuleSaleType> SaleTypes { get; set; } = new();
    public List<DiscountRuleCustomer> Customers { get; set; } = new();
}

public class DiscountRuleTier : BaseEntity
{
    public int DiscountRuleId { get; set; }
    public DiscountRule DiscountRule { get; set; } = null!;
    public decimal MinThreshold { get; set; }
    public DiscountValueType ValueType { get; set; } = DiscountValueType.Percent;
    public decimal Value { get; set; }
}

public class DiscountRuleProduct : BaseEntity
{
    public int DiscountRuleId { get; set; }
    public DiscountRule DiscountRule { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public DateTime? StartDateOverride { get; set; }
    public DateTime? EndDateOverride { get; set; }
    /// <summary>
    /// Optional comma-separated sale type scope override ("0" = base price, "1".. = SaleType.Id). Null inherits from rule.
    /// </summary>
    public string? AllowedSaleTypeIds { get; set; }
}

public class DiscountRuleSaleType : BaseEntity
{
    public int DiscountRuleId { get; set; }
    public DiscountRule DiscountRule { get; set; } = null!;
    public int SaleTypeId { get; set; }
    public SaleType SaleType { get; set; } = null!;
}

public class DiscountRuleCustomer : BaseEntity
{
    public int DiscountRuleId { get; set; }
    public DiscountRule DiscountRule { get; set; } = null!;
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
}

public enum PartyType
{
    Individual = 1,
    Legal = 2,
}

public enum PartyGender
{
    Unspecified = 0,
    Male = 1,
    Female = 2,
}

public enum PartyBalanceNature
{
    Debit = 1,
    Credit = 2,
}

public enum CreditLimitBehavior
{
    Warn = 1,
    Block = 2,
}

public enum PartyPhoneType
{
    Landline = 1,
    Mobile = 2,
}

public class PartyGroup : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public List<Party> Parties { get; set; } = new();
}

public class Party : BaseEntity
{
    public string Code { get; set; } = "";
    public PartyType Type { get; set; } = PartyType.Individual;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyName { get; set; }
    public string DisplayName { get; set; } = "";
    public string? NationalId { get; set; }
    public string? EconomicCode { get; set; }

    public bool IsCustomer { get; set; } = true;
    public bool IsSupplier { get; set; }
    public bool IsSeller { get; set; }

    public int? PartyGroupId { get; set; }
    public PartyGroup? PartyGroup { get; set; }
    public bool IsActive { get; set; } = true;

    public decimal OpeningBalance { get; set; }
    public PartyBalanceNature OpeningBalanceNature { get; set; } = PartyBalanceNature.Debit;
    public int? OpeningDocumentId { get; set; }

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
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<PartyPhone> Phones { get; set; } = new();
    public List<PartyBankAccount> BankAccounts { get; set; } = new();
}

public class PartyPhone : BaseEntity
{
    public int PartyId { get; set; }
    public Party Party { get; set; } = null!;
    public PartyPhoneType Type { get; set; } = PartyPhoneType.Mobile;
    public string Number { get; set; } = "";
    public string? Label { get; set; }
    public bool IsPrimary { get; set; }
}

public class PartyBankAccount : BaseEntity
{
    public int PartyId { get; set; }
    public Party Party { get; set; } = null!;
    public string BankName { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string? Iban { get; set; }
    public string? CardNumber { get; set; }
    public string? AccountHolderName { get; set; }
    public bool IsPrimary { get; set; }
}

public enum ReturnStatus
{
    Draft = 0,
    Suspended = 1,
    Confirmed = 2,
    Cancelled = 3,
}

public enum ReturnItemCondition
{
    Healthy = 1,
    Defective = 2,
    Scrap = 3,
}

public enum ReturnSettlementMethod
{
    Credit = 1,
    Cash = 2,
    Pos = 3,
    BankTransfer = 4,
    Check = 5,
}

public class Warehouse : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsScrapWarehouse { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
}

public class ScrapInventoryEntry : BaseEntity
{
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public ReturnItemCondition Condition { get; set; } = ReturnItemCondition.Defective;
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public DateTime Date { get; set; }
    public string Description { get; set; } = "";
    public string? ReferenceType { get; set; }
    public int? ReferenceId { get; set; }
    public bool IsReversed { get; set; }
    public DateTime? ReversedAt { get; set; }
}

public class SalesReturn : BaseEntity
{
    public int ReturnNumber { get; set; }
    public DateTime Date { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
    public int FiscalYearId { get; set; }
    public ReturnStatus Status { get; set; } = ReturnStatus.Draft;
    public string Reason { get; set; } = "";
    public string? Notes { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DutiesRate { get; set; }
    public decimal DutiesAmount { get; set; }
    public decimal ShippingRefund { get; set; }
    public int? AccountingDocumentId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public decimal GrossSubTotal => Lines.Sum(l => l.GrossTotal);
    public decimal LineDiscountsTotal => Lines.Sum(l => l.DiscountAmount);
    public decimal SubTotalAfterLineDiscounts => Lines.Sum(l => l.LineTotal);
    public decimal TotalDiscount => LineDiscountsTotal + Discount;
    public decimal Total => SubTotalAfterLineDiscounts - Discount + TaxAmount + DutiesAmount + ShippingRefund;
    public decimal TotalCost => Lines.Sum(l => l.TotalCost);

    public List<SalesReturnLine> Lines { get; set; } = new();
    public List<SalesReturnSettlement> Settlements { get; set; } = new();
}

public class SalesReturnLine : BaseEntity
{
    public int SalesReturnId { get; set; }
    public SalesReturn SalesReturn { get; set; } = null!;
    public int? SalesInvoiceLineId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal UnitCost { get; set; }
    public ReturnItemCondition Condition { get; set; } = ReturnItemCondition.Healthy;
    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }
    public string? Description { get; set; }

    public decimal GrossTotal => Quantity * UnitPrice;
    public decimal LineTotal => GrossTotal - DiscountAmount;
    public decimal TotalCost => Quantity * UnitCost;
}

public class SalesReturnSettlement : BaseEntity
{
    public int SalesReturnId { get; set; }
    public SalesReturn SalesReturn { get; set; } = null!;
    public ReturnSettlementMethod Method { get; set; } = ReturnSettlementMethod.Credit;
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? CheckId { get; set; }
    public Check? Check { get; set; }
    public int? PaymentId { get; set; }
    public string? CheckNumber { get; set; }
    public string? BankName { get; set; }
    public DateTime? CheckDueDate { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Description { get; set; }
}

public class PurchaseReturn : BaseEntity
{
    public int ReturnNumber { get; set; }
    public DateTime Date { get; set; }
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public int PurchaseInvoiceId { get; set; }
    public PurchaseInvoice PurchaseInvoice { get; set; } = null!;
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
    public int FiscalYearId { get; set; }
    public ReturnStatus Status { get; set; } = ReturnStatus.Draft;
    public string Reason { get; set; } = "";
    public string? Notes { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DutiesRate { get; set; }
    public decimal DutiesAmount { get; set; }
    public decimal ShippingRefund { get; set; }
    public int? AccountingDocumentId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }

    public decimal GrossSubTotal => Lines.Sum(l => l.GrossTotal);
    public decimal LineDiscountsTotal => Lines.Sum(l => l.DiscountAmount);
    public decimal SubTotalAfterLineDiscounts => Lines.Sum(l => l.LineTotal);
    public decimal TotalDiscount => LineDiscountsTotal + Discount;
    public decimal Total => SubTotalAfterLineDiscounts - Discount + TaxAmount + DutiesAmount + ShippingRefund;

    public List<PurchaseReturnLine> Lines { get; set; } = new();
    public List<PurchaseReturnSettlement> Settlements { get; set; } = new();
}

public class PurchaseReturnLine : BaseEntity
{
    public int PurchaseReturnId { get; set; }
    public PurchaseReturn PurchaseReturn { get; set; } = null!;
    public int? PurchaseInvoiceLineId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal AllocatedInvoiceDiscount { get; set; }
    public decimal AllocatedFreight { get; set; }
    public ReturnItemCondition Condition { get; set; } = ReturnItemCondition.Healthy;
    public string? Description { get; set; }

    public decimal GrossTotal => Quantity * UnitPrice;
    public decimal LineTotal => GrossTotal - DiscountAmount;
    public decimal NetInventoryValue => (LineTotal - AllocatedInvoiceDiscount) + AllocatedFreight;
    public decimal InventoryUnitCost => Quantity > 0m ? NetInventoryValue / Quantity : 0m;
}

public class PurchaseReturnSettlement : BaseEntity
{
    public int PurchaseReturnId { get; set; }
    public PurchaseReturn PurchaseReturn { get; set; } = null!;
    public ReturnSettlementMethod Method { get; set; } = ReturnSettlementMethod.Credit;
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? CheckId { get; set; }
    public Check? Check { get; set; }
    public int? ReceiptId { get; set; }
    public string? CheckNumber { get; set; }
    public string? BankName { get; set; }
    public DateTime? CheckDueDate { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Description { get; set; }
}

public enum PosPspType
{
    GenericLocalHttpBridge = 1,
    SamanSep = 2,
    BehPardakhtMellat = 3,
    ParsianTop = 4,
    IranKish = 5,
    SadadMelli = 6,
    AsanPardakht = 7,
    PasargadPep = 8,
    SepehrSaderat = 9,
    Fanava = 10,
    Mabna = 11,
    CustomSdk = 99,
}

public enum PosConnectionType
{
    Lan = 1,
    LocalService = 2,
    Usb = 3,
    Serial = 4,
    SdkDll = 5,
}

public enum PosConnectionStatus
{
    Unknown = 0,
    Connected = 1,
    Disconnected = 2,
    SdkRequired = 3,
    Error = 4,
}

public enum PosTransactionType
{
    Purchase = 1,
    Void = 2,
    Refund = 3,
}

public enum PosTransactionStatus
{
    Pending = 1,
    SendingAmount = 2,
    WaitingForCard = 3,
    Succeeded = 4,
    Failed = 5,
    Cancelled = 6,
    Unknown = 7,
}

public class PosTerminal : BaseEntity
{
    public string Name { get; set; } = "";
    public PosPspType PspType { get; set; } = PosPspType.GenericLocalHttpBridge;
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string TerminalId { get; set; } = "";
    public string? MerchantId { get; set; }
    public string? SerialNumber { get; set; }
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public PosConnectionType ConnectionType { get; set; } = PosConnectionType.Lan;
    public string? IpAddress { get; set; }
    public int? Port { get; set; }
    public string? ComPort { get; set; }
    public string? LocalServiceUrl { get; set; }
    public string? SdkDllPath { get; set; }
    public string? ProtectedCredentials { get; set; }
    public int TimeoutSeconds { get; set; } = 90;
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
    public PosConnectionStatus LastConnectionStatus { get; set; } = PosConnectionStatus.Unknown;
    public DateTime? LastConnectionCheckAt { get; set; }
    public string? LastConnectionMessage { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class PosTransaction : BaseEntity
{
    public string IdempotencyKey { get; set; } = "";
    public int PosTerminalId { get; set; }
    public PosTerminal PosTerminal { get; set; } = null!;
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public PosPspType PspType { get; set; }
    public string TerminalIdSnapshot { get; set; } = "";
    public string TerminalNameSnapshot { get; set; } = "";
    public PosTransactionType TransactionType { get; set; } = PosTransactionType.Purchase;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IRR";
    public PosTransactionStatus Status { get; set; } = PosTransactionStatus.Pending;
    public string? TraceNumber { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? MaskedCardNumber { get; set; }
    public string? ResponseCode { get; set; }
    public string? ResponseMessage { get; set; }
    public string? RawStatusNote { get; set; }
    public int? OriginalPosTransactionId { get; set; }
    public int? SalesInvoiceId { get; set; }
    public int? ReceiptId { get; set; }
    public int? BankTransactionId { get; set; }
    public int? AccountingDocumentId { get; set; }
    public int FiscalYearId { get; set; }
    public bool IsLinked { get; set; }
    public bool RequiresRecovery { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}

// =========================================================================
// Dasht 9-Module Entities (Expense Sheet, Offsets, Cashiers, Fixed Assets)
// =========================================================================

public class ExpensePaymentLine : BaseEntity
{
    public int ExpenseId { get; set; }
    public Expense Expense { get; set; } = null!;
    public VoucherMethodKind Method { get; set; }
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? CheckId { get; set; }
    public Check? Check { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? BankName { get; set; }
    public string? BranchName { get; set; }
    public DateTime? DueDate { get; set; }
    public string? Description { get; set; }
}

public enum OffsetDirection
{
    Receivable = 1,
    Payable = 2,
}

public class AccountOffset : BaseEntity
{
    public int OffsetNumber { get; set; }
    public DateTime Date { get; set; }
    public int FirstPartyId { get; set; }
    public Party FirstParty { get; set; } = null!;
    public int SecondPartyId { get; set; }
    public Party SecondParty { get; set; } = null!;
    public decimal Amount { get; set; }
    public string? ReferenceNumber { get; set; }
    public string Description { get; set; } = "";
    public int? AccountingDocumentId { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int FiscalYearId { get; set; }

    public List<AccountOffsetLine> Lines { get; set; } = new();
}

public class AccountOffsetLine : BaseEntity
{
    public int AccountOffsetId { get; set; }
    public AccountOffset AccountOffset { get; set; } = null!;
    public int PartyId { get; set; }
    public Party Party { get; set; } = null!;
    public OffsetDirection Direction { get; set; }
    public string? TargetType { get; set; } // SalesInvoice | PurchaseInvoice | SalesReturn | PurchaseReturn
    public int? TargetId { get; set; }
    public decimal Amount { get; set; }
    public string? Description { get; set; }
}

public class CashierProfile : BaseEntity
{
    public string Code { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int? PartyId { get; set; }
    public Party? Party { get; set; }
    public string? Username { get; set; }
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CashierCloseRecord : BaseEntity
{
    public int CloseNumber { get; set; }
    public int CashierProfileId { get; set; }
    public CashierProfile CashierProfile { get; set; } = null!;
    public int TreasuryAccountId { get; set; }
    public TreasuryAccount TreasuryAccount { get; set; } = null!;
    public DateTime PeriodFrom { get; set; }
    public DateTime PeriodTo { get; set; }
    public DateTime CloseDate { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal CountedCash { get; set; }
    public decimal DifferenceAmount { get; set; } // CountedCash - ExpectedCash (+ overage, - shortage)
    public decimal HandoverAmount { get; set; }
    public int? CentralCashAccountId { get; set; }
    public TreasuryAccount? CentralCashAccount { get; set; }
    public string? DifferenceReason { get; set; }
    public int? DifferenceDocumentId { get; set; }
    public string? HandoverTransferGroupId { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int FiscalYearId { get; set; }
}

public enum FixedAssetStatus
{
    Active = 1,
    PartiallyDisposed = 2,
    Disposed = 3,
    Cancelled = 4,
}

public enum AssetSettlementKind
{
    Cash = 1,
    Credit = 2,
    Mixed = 3,
}

public enum AssetDisposalReason
{
    Sale = 1,
    Transfer = 2,
    Scrap = 3,
}

public class AssetGroup : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int LedgerAccountId { get; set; }
    public Account LedgerAccount { get; set; } = null!;
    public int? AccumulatedDepreciationAccountId { get; set; }
    public Account? AccumulatedDepreciationAccount { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
}

public class FixedAsset : BaseEntity
{
    public int AssetNumber { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int AssetGroupId { get; set; }
    public AssetGroup AssetGroup { get; set; } = null!;
    public DateTime AcquisitionDate { get; set; }
    public decimal Quantity { get; set; } = 1m;
    public decimal RemainingQuantity { get; set; } = 1m;
    public decimal UnitCost { get; set; }
    public decimal InitialValue { get; set; }
    public decimal AccumulatedDepreciation { get; set; }
    public string? Specifications { get; set; }
    public int? VendorPartyId { get; set; }
    public Party? VendorParty { get; set; }
    public AssetSettlementKind SettlementType { get; set; } = AssetSettlementKind.Cash;
    public FixedAssetStatus Status { get; set; } = FixedAssetStatus.Active;
    public string? Notes { get; set; }
    public int? AccountingDocumentId { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public int FiscalYearId { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<FixedAssetPaymentLine> PaymentLines { get; set; } = new();
    public List<FixedAssetDisposal> Disposals { get; set; } = new();
}

public class FixedAssetPaymentLine : BaseEntity
{
    public int FixedAssetId { get; set; }
    public FixedAsset FixedAsset { get; set; } = null!;
    public VoucherMethodKind Method { get; set; }
    public decimal Amount { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? CheckId { get; set; }
    public Check? Check { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Description { get; set; }
}

public class FixedAssetDisposal : BaseEntity
{
    public int DisposalNumber { get; set; }
    public int FixedAssetId { get; set; }
    public FixedAsset FixedAsset { get; set; } = null!;
    public DateTime DisposalDate { get; set; }
    public decimal Quantity { get; set; } = 1m;
    public AssetDisposalReason Reason { get; set; } = AssetDisposalReason.Sale;
    public decimal BookValue { get; set; }
    public decimal SaleAmount { get; set; }
    public decimal GainOrLoss { get; set; } // SaleAmount - BookValue (+ gain, - loss)
    public int? BuyerPartyId { get; set; }
    public Party? BuyerParty { get; set; }
    public VoucherMethodKind? ReceiptMethod { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public string? ReferenceNumber { get; set; }
    public string Description { get; set; } = "";
    public int? AccountingDocumentId { get; set; }
    public int? ReceiptId { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public int FiscalYearId { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

