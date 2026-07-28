using System.ComponentModel.DataAnnotations;
using ResourceOrderManager.Api.Domain;

namespace ResourceOrderManager.Api.Contracts;

public record ResourceRequest(
    [Required, MaxLength(40)] string Sku,
    [Required, MaxLength(160)] string Name,
    ResourceType Type,
    string? Description,
    string? Category,
    [Required, MaxLength(20)] string Unit,
    string? Barcode,
    bool TrackInventory,
    [Range(0, double.MaxValue)] decimal Quantity,
    [Range(0, double.MaxValue)] decimal ReorderLevel,
    [Range(0, double.MaxValue)] decimal? MaximumStockLevel,
    [Range(0, double.MaxValue)] decimal CostPrice,
    [Range(0, double.MaxValue)] decimal UnitPrice,
    [Required, StringLength(3, MinimumLength = 3)] string Currency,
    bool IsActive,
    uint? Version);

public record CustomerRequest(
    [Required, MaxLength(40)] string CustomerNumber,
    [Required, MaxLength(160)] string Name,
    string? TradingName,
    string? ContactPerson,
    [EmailAddress] string? Email,
    string? Phone,
    string? Address,
    string? ShippingAddress,
    string? TaxNumber,
    [Required, StringLength(3, MinimumLength = 3)] string Currency,
    string? PaymentTerms,
    [Range(0, double.MaxValue)] decimal? CreditLimit,
    string? Notes,
    bool IsActive,
    uint? Version);

public record CounterpartyRequest(
    [Required, MaxLength(40)] string CounterpartyNumber,
    [Required, MaxLength(160)] string Name,
    CounterpartyType Type,
    [EmailAddress] string? Email,
    string? Phone,
    string? Address,
    string? TaxNumber,
    string? ContactPerson,
    string? PaymentTerms,
    string? Notes,
    bool IsActive,
    uint? Version);

public record OrderRequest(
    DateOnly OrderDate,
    DateOnly? DueDate,
    int CustomerId,
    int? CounterpartyId,
    string? Currency,
    string? BillingAddress,
    string? ShippingAddress,
    string? PaymentTerms,
    string? Notes,
    List<OrderItemRequest> Items,
    uint? Version);

public record OrderItemRequest(
    int ResourceId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent = 0,
    decimal TaxPercent = 0);

public record StatusRequest(OrderStatus Status);
public record StockAdjustmentRequest(decimal QuantityDelta, [Required, MaxLength(500)] string Reason, uint? Version);
