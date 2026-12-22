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
}

public enum InvoiceStatus
{
    Confirmed = 1,
    Cancelled = 2,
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
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal Total => Lines.Sum(l => l.LineTotal) - Discount + TaxAmount + ShippingCost;
    public List<SalesInvoiceLine> Lines { get; set; } = new();
}

public class SalesInvoiceLine : BaseEntity
{
    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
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
    public decimal ShippingCost { get; set; }
    public decimal Total => Lines.Sum(l => l.LineTotal) + ShippingCost;
    public List<PurchaseInvoiceLine> Lines { get; set; } = new();
}

public class PurchaseInvoiceLine : BaseEntity
{
    public int PurchaseInvoiceId { get; set; }
    public PurchaseInvoice PurchaseInvoice { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
}

public enum TreasuryAccountType
{
    Cash = 1,
    Bank = 2,
}

public class TreasuryAccount : BaseEntity
{
    public string Name { get; set; } = "";
    public TreasuryAccountType Type { get; set; }
    public string? BankName { get; set; }
    public string? AccountNumber { get; set; }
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
    public int? SalesInvoiceId { get; set; }
    public SalesInvoice? SalesInvoice { get; set; }
    public Check? Check { get; set; }
    public int FiscalYearId { get; set; }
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
    public int? PurchaseInvoiceId { get; set; }
    public PurchaseInvoice? PurchaseInvoice { get; set; }
    public Check? Check { get; set; }
    public int FiscalYearId { get; set; }
}

public enum CheckType
{
    Received = 1,
    Payable = 2,
}

public enum CheckStatus
{
    InHand = 1,
    Deposited = 2,
    Cleared = 3,
    Returned = 4,
    PassedToSupplier = 5,
}

public class Check : BaseEntity
{
    public CheckType Type { get; set; }
    public CheckStatus Status { get; set; }
    public string CheckNumber { get; set; } = "";
    public string? BankName { get; set; }
    public decimal Amount { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime DueDate { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public int? TreasuryAccountId { get; set; }
    public TreasuryAccount? TreasuryAccount { get; set; }
    public int? ReceivableDocumentId { get; set; }
    public int? PaymentId { get; set; }
    public string? Description { get; set; }
    public int FiscalYearId { get; set; }
}

public class ExpenseCategory : BaseEntity
{
    public string Name { get; set; } = "";
    public int LedgerAccountId { get; set; }
    public Account LedgerAccount { get; set; } = null!;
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
