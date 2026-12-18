using Microsoft.EntityFrameworkCore;
using Oficina.Application.Metrics;
using Oficina.Domain.Budget;
using Oficina.Domain.Customers;
using Oficina.Domain.Vehicles;
using Oficina.Domain.Mechanics;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.ServiceOrderHistories;
using Oficina.Domain.Parts;
using Oficina.Domain.Stocks;
using Oficina.Domain.WorkshopServices;

namespace Oficina.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    private const int EnumTextMaxLength = 30;

    private const string UnknownHistoryStatus = "Unknown";

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Customer> Customers { get; set; }
    public DbSet<Vehicle> Vehicles { get; set; }
    public DbSet<Part> Parts { get; set; }
    public DbSet<ServiceOrder> ServiceOrders { get; set; }
    public DbSet<Mechanic> Mechanics { get; set; }
    public DbSet<WorkshopService> WorkshopServices { get; set; }
    public DbSet<ServiceOrderWorkshop> ServiceOrderWorkshops { get; set; }
    public DbSet<StockPart> StockParts { get; set; }
    public DbSet<ServiceOrderHistory> ServiceOrderHistories { get; set; }
    public DbSet<Budget> Budgets { get; set; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var orders = GetOrdersWithPendingEvents();
        var result = base.SaveChanges(acceptAllChangesOnSuccess);
        PublishPersistedEvents(orders);
        return result;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var orders = GetOrdersWithPendingEvents();
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        PublishPersistedEvents(orders);
        return result;
    }

    private ServiceOrder[] GetOrdersWithPendingEvents() => ChangeTracker.Entries<ServiceOrder>()
        .Where(entry => entry.State is EntityState.Added or EntityState.Modified && entry.Entity.DomainEvents.Count > 0)
        .Select(entry => entry.Entity)
        .ToArray();

    private static void PublishPersistedEvents(IEnumerable<ServiceOrder> orders)
    {
        foreach (var order in orders)
        {
            foreach (var domainEvent in order.DomainEvents)
                BusinessMetrics.Record(domainEvent);

            order.ClearDomainEvents();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Email).IsRequired().HasMaxLength(100);
            entity.Property(e => e.TelephoneNumber).IsRequired().HasMaxLength(20);
            entity.Property(e => e.CreateDate).IsRequired();
            entity.Property(e => e.Document).IsRequired().HasMaxLength(20);
            entity.Property(e => e.IsActive).IsRequired();
            entity.HasIndex(e => e.Document).IsUnique();
        });

        modelBuilder.Entity<Vehicle>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Customer)
                .WithMany(c => c.Vehicles)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Plate).IsRequired().HasMaxLength(8);
            entity.Property(e => e.Brand).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Model).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Year).IsRequired();
            entity.Property(e => e.Category).IsRequired().HasConversion<string>().HasMaxLength(EnumTextMaxLength);
            entity.Property(e => e.IsActive).IsRequired();
            entity.HasIndex(e => e.Plate).IsUnique();
        });

        modelBuilder.Entity<Part>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.UnitPrice).IsRequired().HasColumnType("decimal(18,2)");
            entity.Property(e => e.Code).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Kind).IsRequired().HasConversion<string>().HasMaxLength(EnumTextMaxLength);
            entity.Property(e => e.CreateDate).IsRequired();
            entity.Property(e => e.UpdateDate);
            entity.Property(e => e.IsActive).IsRequired();
            entity.HasIndex(e => e.Code).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_Parts_UnitPrice", "\"UnitPrice\" >= 0"));
        });

        modelBuilder.Entity<ServiceOrder>(e =>
        {
            e.HasKey(e => e.Id);
            e.HasOne(e => e.Customer)
                .WithMany(c => c.ServiceOrders)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
            e.HasOne(e => e.Vehicle)
                .WithMany()
                .HasForeignKey(e => e.VehicleId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(e => e.Mechanic)
                .WithMany()
                .HasForeignKey(e => e.MechanicId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(e => e.Description).HasMaxLength(500);
            e.Property(e => e.CheckList).HasMaxLength(1000).IsRequired(false); ;
            e.Property(e => e.Status).HasConversion<string>().HasMaxLength(EnumTextMaxLength).IsConcurrencyToken();
            e.Property(e => e.CreatedAt).IsRequired();
            e.Property(e => e.StatusEnteredAt).IsConcurrencyToken();
            e.Ignore(e => e.DomainEvents);
            e.Property(e => e.TotalParts).HasColumnType("decimal(18,2)");
            e.HasIndex(e => new { e.Status, e.CreatedAt });
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ServiceOrders_Status",
                    $"\"Status\" IN ({ToSqlList(Enum.GetNames<ServiceOrderStatus>())})");
                t.HasCheckConstraint("CK_ServiceOrders_TotalParts", "\"TotalParts\" >= 0");
            });
            e.HasMany(e => e.Parts)
                .WithOne(part => part.OrderService)
                .HasForeignKey(part => part.OrderServiceId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasMany(e => e.WorkshopServices)
                .WithOne(ws => ws.ServiceOrder)
                .HasForeignKey(ws => ws.ServiceOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Mechanic>(e =>
        {
            e.HasKey(e => e.Id);
            e.Property(e => e.Name).IsRequired().HasMaxLength(100);
            e.Property(e => e.IsActive).IsRequired();
        });

        modelBuilder.Entity<WorkshopService>(e =>
        {
            e.HasKey(e => e.Id);
            e.Property(e => e.Name).IsRequired().HasMaxLength(100);
            e.Property(e => e.Description).IsRequired().HasMaxLength(500);
            e.Property(e => e.UnitPrice).IsRequired().HasColumnType("decimal(18,2)");
            e.Property(e => e.EstimatedDurationMinutes).IsRequired();
            e.Property(e => e.IsActive).IsRequired();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_WorkshopServices_UnitPrice", "\"UnitPrice\" >= 0");
                t.HasCheckConstraint("CK_WorkshopServices_EstimatedDurationMinutes", "\"EstimatedDurationMinutes\" > 0");
            });
        });

        modelBuilder.Entity<ServiceOrderWorkshop>(e =>
        {
            e.HasKey(e => e.Id);
            e.HasOne(e => e.ServiceOrder)
                .WithMany(so => so.WorkshopServices)
                .HasForeignKey(e => e.ServiceOrderId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
            e.HasOne(e => e.WorkshopService)
                .WithMany()
                .HasForeignKey(e => e.WorkshopServiceId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
        });

        modelBuilder.Entity<ServiceOrderHistory>(e =>
        {
            e.HasKey(e => e.Id);
            e.HasOne(e => e.OrderService)
                .WithMany()
                .HasForeignKey(e => e.OrderServiceId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
            e.Property(e => e.StatusName).IsRequired().HasMaxLength(EnumTextMaxLength);
            e.Property(e => e.CreatedDate).IsRequired();
            e.HasIndex(e => new { e.OrderServiceId, e.CreatedDate });
            e.ToTable(t => t.HasCheckConstraint("CK_ServiceOrderHistories_StatusName",
                $"\"StatusName\" IN ({ToSqlList([.. Enum.GetNames<ServiceOrderStatus>(), UnknownHistoryStatus])})"));
        });

        modelBuilder.Entity<ServiceOrderPart>(e =>
        {
            e.HasKey(e => e.Id);
            e.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
            e.Property(e => e.QuantityUsed).IsRequired();
            e.ToTable(t => t.HasCheckConstraint("CK_ServiceOrderPart_QuantityUsed", "\"QuantityUsed\" > 0"));
        });

        modelBuilder.Entity<StockPart>(e =>
        {
            e.HasKey(e => e.Id);
            e.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
            e.Property(e => e.CreatedDate).IsRequired();
            e.Property(e => e.Quantity).IsRequired();
            e.HasIndex(e => e.PartId).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_StockParts_Quantity", "\"Quantity\" >= 0"));
        });

        modelBuilder.Entity<Budget>(e =>
        {
            e.HasKey(e => e.Id);
            e.HasOne<Customer>()
                .WithMany()
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
            e.HasOne<ServiceOrder>()
                .WithMany()
                .HasForeignKey(e => e.ServiceOrderId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
            e.HasIndex(e => e.ServiceOrderId);
            e.Property(e => e.CreatedAt).IsRequired();
            e.Property(e => e.TotalValue).HasColumnType("decimal(18,2)").IsRequired();
            e.Property(e => e.IsApproved);
            e.ToTable(t => t.HasCheckConstraint("CK_Budgets_TotalValue", "\"TotalValue\" >= 0"));
        });

        modelBuilder.Entity<BudgetParts>(e =>
        {
            e.HasKey(e => e.Id);
            e.HasOne(e => e.Budget)
                .WithMany(e => e.Parts)
                .HasForeignKey(e => e.BudgetId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(e => e.PartName).IsRequired().HasMaxLength(100);
            e.Property(e => e.UnitPrice).IsRequired().HasColumnType("decimal(18,2)");
            e.Property(e => e.Quantity).IsRequired();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_BudgetParts_Quantity", "\"Quantity\" > 0");
                t.HasCheckConstraint("CK_BudgetParts_UnitPrice", "\"UnitPrice\" >= 0");
            });
        });

        modelBuilder.Entity<BudgetWorkshopServices>(e =>
        {
            e.HasKey(e => e.Id);
            e.HasOne(e => e.Budget)
                .WithMany(e => e.WorkshopServices)
                .HasForeignKey(e => e.BudgetId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(e => e.WorkshopService)
                .WithMany()
                .HasForeignKey(e => e.WorkshopServiceId)
                .OnDelete(DeleteBehavior.Restrict);
            e.Property(e => e.WorkshopServiceName).IsRequired().HasMaxLength(100);
            e.Property(e => e.UnitPrice).IsRequired().HasColumnType("decimal(18,2)");
            e.ToTable(t => t.HasCheckConstraint("CK_BudgetWorkshopServices_UnitPrice", "\"UnitPrice\" >= 0"));
        });
    }

    private static string ToSqlList(IEnumerable<string> values) =>
        string.Join(", ", values.Select(value => $"'{value}'"));
}
