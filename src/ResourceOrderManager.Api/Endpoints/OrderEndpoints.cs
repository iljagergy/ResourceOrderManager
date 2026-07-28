using Microsoft.EntityFrameworkCore;
using ResourceOrderManager.Api.Application;
using ResourceOrderManager.Api.Contracts;
using ResourceOrderManager.Api.Domain;
using ResourceOrderManager.Api.Infrastructure;

namespace ResourceOrderManager.Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders").RequireAuthorization();
        group.MapGet("/", async (AppDbContext db, string? status, int page = 1, int pageSize = 50) =>
        {
            var query = db.Orders.AsNoTracking().Include(x=>x.Customer).Include(x=>x.Counterparty).Include(x=>x.Items).ThenInclude(x=>x.Resource).AsQueryable();
            if (Enum.TryParse<OrderStatus>(status, true, out var parsed)) query = query.Where(x=>x.Status==parsed);
            return Results.Ok(await query.OrderByDescending(x=>x.OrderDate).ThenByDescending(x=>x.Id).Skip((Math.Max(1,page)-1)*Math.Clamp(pageSize,1,100)).Take(Math.Clamp(pageSize,1,100)).ToListAsync());
        });
        group.MapGet("/{id:int}", async (int id, AppDbContext db) => await db.Orders.AsNoTracking().Include(x=>x.Customer).Include(x=>x.Counterparty).Include(x=>x.Items).ThenInclude(x=>x.Resource).FirstOrDefaultAsync(x=>x.Id==id) is { } x ? Results.Ok(x) : Results.NotFound());
        group.MapPost("/", async (OrderRequest request, OrderService service, CancellationToken ct) => Results.Created("/api/orders", await service.CreateAsync(request,ct)));
        group.MapPut("/{id:int}", async (int id, OrderRequest request, OrderService service, CancellationToken ct) => { await service.UpdateAsync(id,request,ct); return Results.NoContent(); });
        group.MapPatch("/{id:int}/status", async (int id, StatusRequest request, OrderService service, CancellationToken ct) => { await service.ChangeStatusAsync(id,request.Status,ct); return Results.NoContent(); });
        group.MapDelete("/{id:int}", async (int id, OrderService service, CancellationToken ct) => { await service.DeleteAsync(id,ct); return Results.NoContent(); });
        return app;
    }
}
