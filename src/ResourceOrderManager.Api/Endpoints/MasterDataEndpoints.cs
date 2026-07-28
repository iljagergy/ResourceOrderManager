using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResourceOrderManager.Api.Application;
using ResourceOrderManager.Api.Contracts;
using ResourceOrderManager.Api.Domain;
using ResourceOrderManager.Api.Infrastructure;

namespace ResourceOrderManager.Api.Endpoints;

public static class MasterDataEndpoints
{
    public static IEndpointRouteBuilder MapMasterDataEndpoints(this IEndpointRouteBuilder app)
    {
        var resources = app.MapGroup("/api/resources").RequireAuthorization();
        resources.MapGet("/", async (AppDbContext db, string? search, int page = 1, int pageSize = 50) =>
        {
            var query = db.Resources.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Name.Contains(search) || x.Sku.Contains(search));
            return Results.Ok(await query.OrderBy(x => x.Name).Skip(Offset(page, pageSize)).Take(Limit(pageSize)).ToListAsync());
        });
        resources.MapGet("/{id:int}", async (int id, AppDbContext db) => await db.Resources.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) is { } x ? Results.Ok(x) : Results.NotFound());
        resources.MapGet("/{id:int}/movements", async (int id, AppDbContext db) => Results.Ok(await db.StockMovements.AsNoTracking().Where(x => x.ResourceId == id).OrderByDescending(x => x.CreatedAt).Take(200).ToListAsync()));
        resources.MapPost("/", CreateResource).RequireAuthorization("AdminOnly");
        resources.MapPut("/{id:int}", UpdateResource).RequireAuthorization("AdminOnly");
        resources.MapPost("/{id:int}/adjust-stock", AdjustStock).RequireAuthorization("AdminOnly");
        resources.MapDelete("/{id:int}", async (int id, AppDbContext db) => await Deactivate(db.Resources, id, db)).RequireAuthorization("AdminOnly");

        var customers = app.MapGroup("/api/customers").RequireAuthorization();
        customers.MapGet("/", async (AppDbContext db, string? search, int page = 1, int pageSize = 50) =>
        {
            var query = db.Customers.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Name.Contains(search) || x.CustomerNumber.Contains(search));
            return Results.Ok(await query.OrderBy(x => x.Name).Skip(Offset(page, pageSize)).Take(Limit(pageSize)).ToListAsync());
        });
        customers.MapGet("/{id:int}", async (int id, AppDbContext db) => await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) is { } x ? Results.Ok(x) : Results.NotFound());
        customers.MapPost("/", CreateCustomer).RequireAuthorization("AdminOnly");
        customers.MapPut("/{id:int}", UpdateCustomer).RequireAuthorization("AdminOnly");
        customers.MapDelete("/{id:int}", async (int id, AppDbContext db) => await Deactivate(db.Customers, id, db)).RequireAuthorization("AdminOnly");

        var counterparties = app.MapGroup("/api/counterparties").RequireAuthorization();
        counterparties.MapGet("/", async (AppDbContext db, string? search, int page = 1, int pageSize = 50) =>
        {
            var query = db.Counterparties.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Name.Contains(search) || x.CounterpartyNumber.Contains(search));
            return Results.Ok(await query.OrderBy(x => x.Name).Skip(Offset(page, pageSize)).Take(Limit(pageSize)).ToListAsync());
        });
        counterparties.MapGet("/{id:int}", async (int id, AppDbContext db) => await db.Counterparties.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) is { } x ? Results.Ok(x) : Results.NotFound());
        counterparties.MapPost("/", CreateCounterparty).RequireAuthorization("AdminOnly");
        counterparties.MapPut("/{id:int}", UpdateCounterparty).RequireAuthorization("AdminOnly");
        counterparties.MapDelete("/{id:int}", async (int id, AppDbContext db) => await Deactivate(db.Counterparties, id, db)).RequireAuthorization("AdminOnly");
        return app;
    }

    private static async Task<IResult> CreateResource([FromBody] ResourceRequest input, AppDbContext db, ICurrentUser user)
    {
        if (Validate(input) is { } invalid) return invalid;
        if (input.Type == ResourceType.Service && input.TrackInventory) return Bad("Services cannot track inventory.");
        var entity = new Resource(); Apply(entity, input); db.Resources.Add(entity); await db.SaveChangesAsync();
        if (entity.TrackInventory && entity.Quantity != 0) { db.StockMovements.Add(Movement(entity, entity.Quantity, StockMovementType.OpeningBalance, "Opening balance", user.UserId)); await db.SaveChangesAsync(); }
        return Results.Created($"/api/resources/{entity.Id}", entity);
    }

    private static async Task<IResult> UpdateResource(int id, ResourceRequest input, AppDbContext db)
    {
        if (Validate(input) is { } invalid) return invalid;
        var entity = await db.Resources.FindAsync(id); if (entity is null) return Results.NotFound();
        if (input.Quantity != entity.Quantity) return Bad("Use the stock adjustment endpoint to change quantity.");
        SetVersion(entity, input.Version); Apply(entity, input);
        return await Save(db);
    }

    private static async Task<IResult> AdjustStock(int id, StockAdjustmentRequest input, AppDbContext db, ICurrentUser user)
    {
        if (Validate(input) is { } invalid) return invalid;
        var entity = await db.Resources.FindAsync(id); if (entity is null) return Results.NotFound();
        if (!entity.TrackInventory) return Bad("This resource does not track inventory.");
        if (entity.Quantity + input.QuantityDelta < 0) return Bad("The adjustment would make stock negative.");
        SetVersion(entity, input.Version); entity.Quantity += input.QuantityDelta;
        db.StockMovements.Add(Movement(entity, input.QuantityDelta, StockMovementType.Adjustment, input.Reason, user.UserId));
        return await Save(db);
    }

    private static async Task<IResult> CreateCustomer(CustomerRequest input, AppDbContext db)
    {
        if (Validate(input) is { } invalid) return invalid;
        var entity = new Customer(); Apply(entity, input); db.Customers.Add(entity); await db.SaveChangesAsync();
        return Results.Created($"/api/customers/{entity.Id}", entity);
    }

    private static async Task<IResult> UpdateCustomer(int id, CustomerRequest input, AppDbContext db)
    {
        if (Validate(input) is { } invalid) return invalid;
        var entity = await db.Customers.FindAsync(id); if (entity is null) return Results.NotFound();
        SetVersion(entity, input.Version); Apply(entity, input); return await Save(db);
    }

    private static async Task<IResult> CreateCounterparty(CounterpartyRequest input, AppDbContext db)
    {
        if (Validate(input) is { } invalid) return invalid;
        var entity = new Counterparty(); Apply(entity, input); db.Counterparties.Add(entity); await db.SaveChangesAsync();
        return Results.Created($"/api/counterparties/{entity.Id}", entity);
    }

    private static async Task<IResult> UpdateCounterparty(int id, CounterpartyRequest input, AppDbContext db)
    {
        if (Validate(input) is { } invalid) return invalid;
        var entity = await db.Counterparties.FindAsync(id); if (entity is null) return Results.NotFound();
        SetVersion(entity, input.Version); Apply(entity, input); return await Save(db);
    }

    private static void Apply(Resource x, ResourceRequest r) { x.Sku=r.Sku.Trim();x.Name=r.Name.Trim();x.Type=r.Type;x.Description=Clean(r.Description);x.Category=Clean(r.Category);x.Unit=r.Unit.Trim();x.Barcode=Clean(r.Barcode);x.TrackInventory=r.TrackInventory;x.Quantity=r.Quantity;x.ReorderLevel=r.ReorderLevel;x.MaximumStockLevel=r.MaximumStockLevel;x.CostPrice=r.CostPrice;x.UnitPrice=r.UnitPrice;x.Currency=r.Currency.Trim().ToUpperInvariant();x.IsActive=r.IsActive; }
    private static void Apply(Customer x, CustomerRequest r) { x.CustomerNumber=r.CustomerNumber.Trim();x.Name=r.Name.Trim();x.TradingName=Clean(r.TradingName);x.ContactPerson=Clean(r.ContactPerson);x.Email=Clean(r.Email);x.Phone=Clean(r.Phone);x.Address=Clean(r.Address);x.ShippingAddress=Clean(r.ShippingAddress);x.TaxNumber=Clean(r.TaxNumber);x.Currency=r.Currency.Trim().ToUpperInvariant();x.PaymentTerms=Clean(r.PaymentTerms);x.CreditLimit=r.CreditLimit;x.Notes=Clean(r.Notes);x.IsActive=r.IsActive; }
    private static void Apply(Counterparty x, CounterpartyRequest r) { x.CounterpartyNumber=r.CounterpartyNumber.Trim();x.Name=r.Name.Trim();x.Type=r.Type;x.Email=Clean(r.Email);x.Phone=Clean(r.Phone);x.Address=Clean(r.Address);x.TaxNumber=Clean(r.TaxNumber);x.ContactPerson=Clean(r.ContactPerson);x.PaymentTerms=Clean(r.PaymentTerms);x.Notes=Clean(r.Notes);x.IsActive=r.IsActive; }

    private static async Task<IResult> Deactivate<T>(DbSet<T> set, int id, AppDbContext db) where T : AuditableEntity
    {
        var entity = await set.FindAsync(id); if (entity is null) return Results.NotFound();
        typeof(T).GetProperty("IsActive")?.SetValue(entity, false); return await Save(db);
    }
    private static async Task<IResult> Save(AppDbContext db) { try { await db.SaveChangesAsync(); return Results.NoContent(); } catch (DbUpdateConcurrencyException) { return Results.Conflict(new { message="This record was changed by another user. Refresh and try again." }); } }
    private static IResult? Validate<T>(T model) { var results=new List<ValidationResult>(); return Validator.TryValidateObject(model!,new ValidationContext(model!),results,true)?null:Results.ValidationProblem(results.GroupBy(x=>x.MemberNames.FirstOrDefault()??"").ToDictionary(x=>x.Key,x=>x.Select(y=>y.ErrorMessage??"Invalid value").ToArray())); }
    private static StockMovement Movement(Resource resource, decimal delta, StockMovementType type, string reason, string userId) => new() { Resource=resource,QuantityDelta=delta,BalanceAfter=resource.Quantity,Type=type,Reason=reason.Trim(),CreatedAt=DateTime.UtcNow,CreatedBy=userId };
    private static void SetVersion(AuditableEntity entity, uint? version) { if(version.HasValue) entity.Version=version.Value; }
    private static IResult Bad(string message) => Results.BadRequest(new { message });
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value)?null:value.Trim();
    private static int Limit(int size) => Math.Clamp(size,1,100);
    private static int Offset(int page,int size) => (Math.Max(page,1)-1)*Limit(size);
}
