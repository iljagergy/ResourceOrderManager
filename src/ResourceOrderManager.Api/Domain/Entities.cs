using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ResourceOrderManager.Api.Domain;

public abstract class AuditableEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    [MaxLength(100)] public string CreatedBy { get; set; } = "system";
    public DateTime UpdatedAt { get; set; }
    [MaxLength(100)] public string UpdatedBy { get; set; } = "system";
    public uint Version { get; set; }
}

public enum ResourceType { Goods, Service }

public class Resource : AuditableEntity
{
    [Required, MaxLength(40)] public string Sku { get; set; } = "";
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    public ResourceType Type { get; set; } = ResourceType.Goods;
    [MaxLength(500)] public string? Description { get; set; }
    [MaxLength(100)] public string? Category { get; set; }
    [Required, MaxLength(20)] public string Unit { get; set; } = "pcs";
    [MaxLength(80)] public string? Barcode { get; set; }
    public bool TrackInventory { get; set; } = true;
    [Range(0, double.MaxValue)] public decimal Quantity { get; set; }
    [Range(0, double.MaxValue)] public decimal ReorderLevel { get; set; }
    [Range(0, double.MaxValue)] public decimal? MaximumStockLevel { get; set; }
    [Range(0, double.MaxValue)] public decimal CostPrice { get; set; }
    [Range(0, double.MaxValue)] public decimal UnitPrice { get; set; }
    [Required, MaxLength(3)] public string Currency { get; set; } = "EUR";
    public bool IsActive { get; set; } = true;
}

public class Customer : AuditableEntity
{
    [Required, MaxLength(40)] public string CustomerNumber { get; set; } = "";
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    [MaxLength(160)] public string? TradingName { get; set; }
    [MaxLength(160)] public string? ContactPerson { get; set; }
    [EmailAddress, MaxLength(160)] public string? Email { get; set; }
    [MaxLength(40)] public string? Phone { get; set; }
    [MaxLength(300)] public string? Address { get; set; }
    [MaxLength(300)] public string? ShippingAddress { get; set; }
    [MaxLength(40)] public string? TaxNumber { get; set; }
    [Required, MaxLength(3)] public string Currency { get; set; } = "EUR";
    [MaxLength(80)] public string? PaymentTerms { get; set; }
    [Range(0, double.MaxValue)] public decimal? CreditLimit { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

public enum CounterpartyType { Supplier, Carrier, Contractor, Partner }

public class Counterparty : AuditableEntity
{
    [Required, MaxLength(40)] public string CounterpartyNumber { get; set; } = "";
    [Required, MaxLength(160)] public string Name { get; set; } = "";
    public CounterpartyType Type { get; set; } = CounterpartyType.Supplier;
    [EmailAddress, MaxLength(160)] public string? Email { get; set; }
    [MaxLength(40)] public string? Phone { get; set; }
    [MaxLength(300)] public string? Address { get; set; }
    [MaxLength(40)] public string? TaxNumber { get; set; }
    [MaxLength(160)] public string? ContactPerson { get; set; }
    [MaxLength(80)] public string? PaymentTerms { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

public enum OrderStatus { Draft, Confirmed, Completed, Cancelled }

public class Order : AuditableEntity
{
    [Required, MaxLength(30)] public string Number { get; set; } = "";
    public DateOnly OrderDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly? DueDate { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Draft;
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int? CounterpartyId { get; set; }
    public Counterparty? Counterparty { get; set; }
    [Required, MaxLength(3)] public string Currency { get; set; } = "EUR";
    [MaxLength(300)] public string? BillingAddress { get; set; }
    [MaxLength(300)] public string? ShippingAddress { get; set; }
    [MaxLength(80)] public string? PaymentTerms { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    public decimal Total { get; private set; }
    public List<OrderItem> Items { get; set; } = [];

    public void Recalculate() => Total = Items.Sum(x => x.LineTotal);
}

public class OrderItem
{
    public int Id { get; set; }
    [JsonIgnore] public int OrderId { get; set; }
    [JsonIgnore] public Order? Order { get; set; }
    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = null!;
    [Required, MaxLength(160)] public string Description { get; set; } = "";
    [Required, MaxLength(20)] public string Unit { get; set; } = "pcs";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineSubtotal => decimal.Round(Quantity * UnitPrice * (1 - DiscountPercent / 100), 2);
    public decimal LineTotal => decimal.Round(LineSubtotal * (1 + TaxPercent / 100), 2);
}

public enum StockMovementType { OpeningBalance, Adjustment, Reservation, ReservationRelease, Consumption }

public class StockMovement
{
    public long Id { get; set; }
    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = null!;
    public StockMovementType Type { get; set; }
    public decimal QuantityDelta { get; set; }
    public decimal BalanceAfter { get; set; }
    [MaxLength(40)] public string? ReferenceType { get; set; }
    [MaxLength(80)] public string? ReferenceId { get; set; }
    [MaxLength(500)] public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    [MaxLength(100)] public string CreatedBy { get; set; } = "system";
}
