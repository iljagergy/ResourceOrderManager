using System.Data;
using Microsoft.EntityFrameworkCore;
using ResourceOrderManager.Api.Contracts;
using ResourceOrderManager.Api.Domain;
using ResourceOrderManager.Api.Infrastructure;

namespace ResourceOrderManager.Api.Application;

public sealed class OrderService(AppDbContext db, ICurrentUser currentUser)
{
    public async Task<Order> CreateAsync(OrderRequest request, CancellationToken ct)
    {
        var customer = await ValidateRequestAsync(request, ct);
        var resources = await LoadResourcesAsync(request, ct);
        var order = new Order
        {
            Number = await NextOrderNumberAsync(ct), OrderDate = request.OrderDate, DueDate = request.DueDate,
            CustomerId = customer.Id, CounterpartyId = request.CounterpartyId, Currency = NormalizeCurrency(request.Currency ?? customer.Currency),
            BillingAddress = Clean(request.BillingAddress) ?? customer.Address,
            ShippingAddress = Clean(request.ShippingAddress) ?? customer.ShippingAddress ?? customer.Address,
            PaymentTerms = Clean(request.PaymentTerms) ?? customer.PaymentTerms, Notes = Clean(request.Notes)
        };
        order.Items = BuildItems(request, resources);
        order.Recalculate();
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return order;
    }

    public async Task UpdateAsync(int id, OrderRequest request, CancellationToken ct)
    {
        var order = await db.Orders.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new KeyNotFoundException();
        EnsureCanModify(order);
        if (order.Status != OrderStatus.Draft) throw new DomainException("Only draft orders can be edited.");
        ApplyVersion(order, request.Version);
        var customer = await ValidateRequestAsync(request, ct);
        var resources = await LoadResourcesAsync(request, ct);
        order.OrderDate = request.OrderDate; order.DueDate = request.DueDate; order.CustomerId = customer.Id;
        order.CounterpartyId = request.CounterpartyId; order.Currency = NormalizeCurrency(request.Currency ?? customer.Currency);
        order.BillingAddress = Clean(request.BillingAddress) ?? customer.Address;
        order.ShippingAddress = Clean(request.ShippingAddress) ?? customer.ShippingAddress ?? customer.Address;
        order.PaymentTerms = Clean(request.PaymentTerms) ?? customer.PaymentTerms; order.Notes = Clean(request.Notes);
        db.OrderItems.RemoveRange(order.Items);
        order.Items = BuildItems(request, resources);
        order.Recalculate();
        await SaveWithConcurrencyAsync(ct);
    }

    public async Task ChangeStatusAsync(int id, OrderStatus next, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var order = await db.Orders.Include(x => x.Items).ThenInclude(x => x.Resource).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new KeyNotFoundException();
        EnsureCanModify(order);
        var allowed = (order.Status, next) switch
        {
            (OrderStatus.Draft, OrderStatus.Confirmed) => true,
            (OrderStatus.Draft, OrderStatus.Cancelled) => true,
            (OrderStatus.Confirmed, OrderStatus.Completed) => true,
            (OrderStatus.Confirmed, OrderStatus.Cancelled) => currentUser.IsAdmin,
            _ => false
        };
        if (!allowed) throw new DomainException($"Cannot change {order.Status} to {next}.");

        if (order.Status == OrderStatus.Draft && next == OrderStatus.Confirmed)
            foreach (var item in order.Items.Where(x => x.Resource.TrackInventory))
                AddMovement(item.Resource, -item.Quantity, StockMovementType.Reservation, order, "Inventory reserved by order confirmation");
        else if (order.Status == OrderStatus.Confirmed && next == OrderStatus.Cancelled)
            foreach (var item in order.Items.Where(x => x.Resource.TrackInventory))
                AddMovement(item.Resource, item.Quantity, StockMovementType.ReservationRelease, order, "Inventory released by order cancellation");
        else if (order.Status == OrderStatus.Confirmed && next == OrderStatus.Completed)
            foreach (var item in order.Items.Where(x => x.Resource.TrackInventory))
                db.StockMovements.Add(new StockMovement { ResourceId = item.ResourceId, Type = StockMovementType.Consumption,
                    QuantityDelta = 0, BalanceAfter = item.Resource.Quantity, ReferenceType = nameof(Order), ReferenceId = order.Number,
                    Reason = "Reserved inventory consumed", CreatedAt = DateTime.UtcNow, CreatedBy = currentUser.UserId });

        order.Status = next;
        await SaveWithConcurrencyAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var order = await db.Orders.FindAsync([id], ct) ?? throw new KeyNotFoundException();
        EnsureCanModify(order);
        if (order.Status != OrderStatus.Draft) throw new DomainException("Only draft orders can be deleted.");
        db.Orders.Remove(order); await db.SaveChangesAsync(ct);
    }

    private async Task<Customer> ValidateRequestAsync(OrderRequest request, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.CustomerId && x.IsActive, ct)
            ?? throw new DomainException("Choose an active customer.");
        if (request.CounterpartyId is { } counterpartyId && !await db.Counterparties.AnyAsync(x => x.Id == counterpartyId && x.IsActive, ct))
            throw new DomainException("Choose an active counterparty.");
        if (request.Items.Count == 0) throw new DomainException("Add at least one order item.");
        if (request.Items.Any(x => x.ResourceId <= 0 || x.Quantity <= 0 || x.UnitPrice < 0 || x.DiscountPercent is < 0 or > 100 || x.TaxPercent is < 0 or > 100))
            throw new DomainException("Order items contain invalid values.");
        if (request.Items.GroupBy(x => x.ResourceId).Any(x => x.Count() > 1)) throw new DomainException("A resource may appear only once per order.");
        return customer;
    }

    private async Task<Dictionary<int, Resource>> LoadResourcesAsync(OrderRequest request, CancellationToken ct)
    {
        var ids = request.Items.Select(x => x.ResourceId).Distinct().ToArray();
        var resources = await db.Resources.Where(x => ids.Contains(x.Id) && x.IsActive).ToDictionaryAsync(x => x.Id, ct);
        if (resources.Count != ids.Length) throw new DomainException("One or more resources are missing or inactive.");
        return resources;
    }

    private static List<OrderItem> BuildItems(OrderRequest request, IReadOnlyDictionary<int, Resource> resources) => request.Items.Select(x =>
    {
        var resource = resources[x.ResourceId];
        return new OrderItem { ResourceId = x.ResourceId, Description = resource.Name, Unit = resource.Unit,
            Quantity = x.Quantity, UnitPrice = x.UnitPrice, DiscountPercent = x.DiscountPercent, TaxPercent = x.TaxPercent };
    }).ToList();

    private void AddMovement(Resource resource, decimal delta, StockMovementType type, Order order, string reason)
    {
        if (resource.Quantity + delta < 0) throw new DomainException($"Not enough stock for {resource.Name}.");
        resource.Quantity += delta;
        db.StockMovements.Add(new StockMovement { Resource = resource, Type = type, QuantityDelta = delta,
            BalanceAfter = resource.Quantity, ReferenceType = nameof(Order), ReferenceId = order.Number,
            Reason = reason, CreatedAt = DateTime.UtcNow, CreatedBy = currentUser.UserId });
    }

    private void EnsureCanModify(Order order)
    {
        if (!currentUser.IsAdmin && order.CreatedBy != currentUser.UserId)
            throw new ForbiddenException("You can modify only orders that you created.");
    }

    private static void ApplyVersion(AuditableEntity entity, uint? version)
    {
        if (version.HasValue) entity.Version = version.Value;
    }

    private async Task SaveWithConcurrencyAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new DomainException("This record was changed by another user. Refresh and try again."); }
    }

    private async Task<string> NextOrderNumberAsync(CancellationToken ct)
    {
        var prefix = $"ORD-{DateTime.UtcNow:yyyy}-";
        var last = await db.Orders.Where(x => x.Number.StartsWith(prefix)).OrderByDescending(x => x.Number).Select(x => x.Number).FirstOrDefaultAsync(ct);
        var next = last is null ? 1 : int.Parse(last[prefix.Length..]) + 1;
        return $"{prefix}{next:0000}";
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string NormalizeCurrency(string value) => value.Trim().ToUpperInvariant();
}
