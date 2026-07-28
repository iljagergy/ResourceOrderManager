using Microsoft.EntityFrameworkCore;
using ResourceOrderManager.Api.Application;
using ResourceOrderManager.Api.Domain;

namespace ResourceOrderManager.Api.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser) : DbContext(options)
{
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Counterparty> Counterparties => Set<Counterparty>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Resource>().HasIndex(x => x.Sku).IsUnique();
        modelBuilder.Entity<Resource>().HasIndex(x => x.Barcode).IsUnique().HasFilter("\"Barcode\" IS NOT NULL");
        modelBuilder.Entity<Customer>().HasIndex(x => x.CustomerNumber).IsUnique();
        modelBuilder.Entity<Counterparty>().HasIndex(x => x.CounterpartyNumber).IsUnique();
        modelBuilder.Entity<Order>().HasIndex(x => x.Number).IsUnique();
        modelBuilder.Entity<StockMovement>().HasIndex(x => new { x.ResourceId, x.CreatedAt });

        ConfigureMoney<Resource>(modelBuilder, nameof(Resource.CostPrice), nameof(Resource.UnitPrice));
        modelBuilder.Entity<Resource>().Property(x => x.Quantity).HasPrecision(18, 3);
        modelBuilder.Entity<Resource>().Property(x => x.ReorderLevel).HasPrecision(18, 3);
        modelBuilder.Entity<Resource>().Property(x => x.MaximumStockLevel).HasPrecision(18, 3);
        modelBuilder.Entity<Customer>().Property(x => x.CreditLimit).HasPrecision(18, 2);
        modelBuilder.Entity<Order>().Property(x => x.Total).HasPrecision(18, 2);
        modelBuilder.Entity<OrderItem>().Property(x => x.Quantity).HasPrecision(18, 3);
        modelBuilder.Entity<OrderItem>().Property(x => x.UnitPrice).HasPrecision(18, 2);
        modelBuilder.Entity<OrderItem>().Property(x => x.DiscountPercent).HasPrecision(5, 2);
        modelBuilder.Entity<OrderItem>().Property(x => x.TaxPercent).HasPrecision(5, 2);
        modelBuilder.Entity<StockMovement>().Property(x => x.QuantityDelta).HasPrecision(18, 3);
        modelBuilder.Entity<StockMovement>().Property(x => x.BalanceAfter).HasPrecision(18, 3);

        modelBuilder.Entity<Resource>().Property(x => x.Type).HasConversion<string>();
        modelBuilder.Entity<Counterparty>().Property(x => x.Type).HasConversion<string>();
        modelBuilder.Entity<Order>().Property(x => x.Status).HasConversion<string>();
        modelBuilder.Entity<StockMovement>().Property(x => x.Type).HasConversion<string>();
        foreach (var entity in new[] { typeof(Resource), typeof(Customer), typeof(Counterparty), typeof(Order) })
            modelBuilder.Entity(entity).Property(nameof(AuditableEntity.Version)).IsRowVersion();

        modelBuilder.Entity<Order>().HasOne(x => x.Customer).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Order>().HasOne(x => x.Counterparty).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OrderItem>().HasOne(x => x.Resource).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<StockMovement>().HasOne(x => x.Resource).WithMany().OnDelete(DeleteBehavior.Restrict);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var userId = currentUser.UserId;
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = userId;
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = userId;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    private static void ConfigureMoney<T>(ModelBuilder modelBuilder, params string[] properties) where T : class
    {
        foreach (var property in properties) modelBuilder.Entity<T>().Property(property).HasPrecision(18, 2);
    }
}

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Resources.AnyAsync()) return;
        db.Resources.AddRange(
            new Resource { Sku = "MAT-001", Name = "Steel Sheet", Description = "2 mm cold rolled steel", Category = "Raw materials", Unit = "sheet", Quantity = 86, ReorderLevel = 25, CostPrice = 31m, UnitPrice = 42.50m },
            new Resource { Sku = "CMP-014", Name = "Bearing 6204", Description = "Sealed ball bearing", Category = "Components", Unit = "pcs", Quantity = 18, ReorderLevel = 20, CostPrice = 6.20m, UnitPrice = 8.90m },
            new Resource { Sku = "PKG-003", Name = "Shipping Carton L", Description = "Double-wall carton", Category = "Packaging", Unit = "pcs", Quantity = 240, ReorderLevel = 50, CostPrice = 1.40m, UnitPrice = 2.35m });
        db.Customers.AddRange(
            new Customer { CustomerNumber = "CUS-0001", Name = "Northwind Workshop", Email = "orders@northwind.example", Phone = "+49 30 555 0101", Address = "Berlin, Germany", ShippingAddress = "Berlin, Germany", TaxNumber = "DE123456789", PaymentTerms = "Net 30" },
            new Customer { CustomerNumber = "CUS-0002", Name = "Summit Retail GmbH", Email = "buying@summit.example", Phone = "+49 40 555 0137", Address = "Hamburg, Germany", ShippingAddress = "Hamburg, Germany", TaxNumber = "DE987654321", PaymentTerms = "Net 14" });
        db.Counterparties.AddRange(
            new Counterparty { CounterpartyNumber = "SUP-0001", Name = "Atlas Metals", Type = CounterpartyType.Supplier, Email = "sales@atlas.example", ContactPerson = "Marta Klein", Address = "Dortmund, Germany" },
            new Counterparty { CounterpartyNumber = "CAR-0001", Name = "Rapid Freight", Type = CounterpartyType.Carrier, Email = "dispatch@rapid.example", ContactPerson = "Jonas Weber", Address = "Leipzig, Germany" });
        await db.SaveChangesAsync();
        db.StockMovements.AddRange(db.Resources.Local.Where(x => x.TrackInventory).Select(x => new StockMovement
        {
            Resource = x, Type = StockMovementType.OpeningBalance, QuantityDelta = x.Quantity,
            BalanceAfter = x.Quantity, Reason = "Seed opening balance", CreatedAt = DateTime.UtcNow
        }));
        await db.SaveChangesAsync();
    }
}
