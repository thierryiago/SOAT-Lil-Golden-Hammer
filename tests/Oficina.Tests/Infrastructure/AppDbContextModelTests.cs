using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Oficina.Domain.Budget;
using Oficina.Domain.Customers;
using Oficina.Domain.Parts;
using Oficina.Domain.ServiceOrderHistories;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.Stocks;
using Oficina.Domain.Vehicles;
using Oficina.Domain.WorkshopServices;
using Oficina.Infrastructure.Persistence;

namespace Oficina.Tests.Infrastructure;

public sealed class AppDbContextModelTests
{
    [Fact]
    public void Model_can_be_built_with_service_order_part_entity()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=test;Username=test;Password=test")
            .Options;
        using var context = new AppDbContext(options);

        var entityType = context.Model.FindEntityType(typeof(ServiceOrderPart));

        Assert.NotNull(entityType);
    }

    [Fact]
    public void Budget_service_order_index_should_allow_multiple_versions()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=test;Username=test;Password=test")
            .Options;
        using var context = new AppDbContext(options);

        var entityType = context.Model.FindEntityType(typeof(Budget));
        var index = entityType!.GetIndexes().Single(candidate =>
            candidate.Properties.Single().Name == nameof(Budget.ServiceOrderId));

        Assert.False(index.IsUnique);
    }

    [Fact]
    public void Migrations_should_include_multiple_budget_versions_change()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=test;Username=test;Password=test")
            .Options;
        using var context = new AppDbContext(options);

        Assert.Contains(
            "20260829120000_AllowMultipleBudgetsPerServiceOrder",
            context.Database.GetMigrations());
    }

    [Fact]
    public void Migrations_should_include_the_relational_model_review()
    {
        using var context = CreateNpgsqlContext();

        Assert.Contains(
            "20261210010141_ReviewRelationalModelIndexesAndConstraints",
            context.Database.GetMigrations());
    }

    [Theory]
    [InlineData(typeof(Customer), nameof(Customer.Document))]
    [InlineData(typeof(Vehicle), nameof(Vehicle.Plate))]
    [InlineData(typeof(Part), nameof(Part.Code))]
    [InlineData(typeof(StockPart), nameof(StockPart.PartId))]
    public void Natural_keys_should_have_unique_indexes(Type entity, string property)
    {
        using var context = CreateNpgsqlContext();

        var index = FindIndex(context, entity, property);

        Assert.True(index.IsUnique);
    }

    [Fact]
    public void Service_orders_should_be_indexed_by_status_and_creation_date_for_the_prioritized_listing()
    {
        using var context = CreateNpgsqlContext();

        var index = FindIndex(context, typeof(ServiceOrder), nameof(ServiceOrder.Status), nameof(ServiceOrder.CreatedAt));

        Assert.False(index.IsUnique);
    }

    [Fact]
    public void Service_order_history_should_be_indexed_by_order_and_date_without_a_redundant_foreign_key_index()
    {
        using var context = CreateNpgsqlContext();
        var entityType = context.Model.FindEntityType(typeof(ServiceOrderHistory))!;

        FindIndex(context, typeof(ServiceOrderHistory),
            nameof(ServiceOrderHistory.OrderServiceId), nameof(ServiceOrderHistory.CreatedDate));
        Assert.DoesNotContain(entityType.GetIndexes(), index =>
            index.Properties.Select(property => property.Name).SequenceEqual([nameof(ServiceOrderHistory.OrderServiceId)]));
    }

    [Theory]
    [InlineData(typeof(Vehicle), typeof(Customer))]
    [InlineData(typeof(ServiceOrder), typeof(Customer))]
    [InlineData(typeof(Budget), typeof(Customer))]
    [InlineData(typeof(ServiceOrderPart), typeof(Part))]
    [InlineData(typeof(StockPart), typeof(Part))]
    [InlineData(typeof(BudgetParts), typeof(Part))]
    [InlineData(typeof(ServiceOrderWorkshop), typeof(WorkshopService))]
    [InlineData(typeof(BudgetWorkshopServices), typeof(WorkshopService))]
    public void References_to_registrations_should_restrict_physical_deletion(Type dependent, Type principal)
    {
        using var context = CreateNpgsqlContext();

        Assert.Equal(DeleteBehavior.Restrict, FindForeignKey(context, dependent, principal).DeleteBehavior);
    }

    [Theory]
    [InlineData(typeof(ServiceOrderPart), typeof(ServiceOrder))]
    [InlineData(typeof(ServiceOrderWorkshop), typeof(ServiceOrder))]
    [InlineData(typeof(ServiceOrderHistory), typeof(ServiceOrder))]
    [InlineData(typeof(Budget), typeof(ServiceOrder))]
    [InlineData(typeof(BudgetParts), typeof(Budget))]
    [InlineData(typeof(BudgetWorkshopServices), typeof(Budget))]
    public void Items_owned_by_an_aggregate_should_be_deleted_with_it(Type dependent, Type principal)
    {
        using var context = CreateNpgsqlContext();

        Assert.Equal(DeleteBehavior.Cascade, FindForeignKey(context, dependent, principal).DeleteBehavior);
    }

    [Theory]
    [InlineData(typeof(ServiceOrder), "CK_ServiceOrders_Status")]
    [InlineData(typeof(ServiceOrder), "CK_ServiceOrders_TotalParts")]
    [InlineData(typeof(ServiceOrderHistory), "CK_ServiceOrderHistories_StatusName")]
    [InlineData(typeof(ServiceOrderPart), "CK_ServiceOrderPart_QuantityUsed")]
    [InlineData(typeof(StockPart), "CK_StockParts_Quantity")]
    [InlineData(typeof(Part), "CK_Parts_UnitPrice")]
    [InlineData(typeof(WorkshopService), "CK_WorkshopServices_UnitPrice")]
    [InlineData(typeof(WorkshopService), "CK_WorkshopServices_EstimatedDurationMinutes")]
    [InlineData(typeof(Budget), "CK_Budgets_TotalValue")]
    [InlineData(typeof(BudgetParts), "CK_BudgetParts_Quantity")]
    [InlineData(typeof(BudgetParts), "CK_BudgetParts_UnitPrice")]
    [InlineData(typeof(BudgetWorkshopServices), "CK_BudgetWorkshopServices_UnitPrice")]
    public void Business_invariants_should_be_enforced_by_check_constraints(Type entity, string constraintName)
    {
        using var context = CreateNpgsqlContext();

        Assert.Contains(DesignTimeModel(context).FindEntityType(entity)!.GetCheckConstraints(),
            constraint => constraint.Name == constraintName);
    }

    [Fact]
    public void Service_order_status_check_should_accept_exactly_the_enum_values()
    {
        using var context = CreateNpgsqlContext();

        var sql = FindCheckConstraintSql(context, typeof(ServiceOrder), "CK_ServiceOrders_Status");

        foreach (var status in Enum.GetNames<ServiceOrderStatus>())
            Assert.Contains($"'{status}'", sql);
        Assert.DoesNotContain("'Unknown'", sql);
    }

    [Fact]
    public void History_status_check_should_also_accept_the_unknown_placeholder()
    {
        using var context = CreateNpgsqlContext();

        var sql = FindCheckConstraintSql(context, typeof(ServiceOrderHistory), "CK_ServiceOrderHistories_StatusName");

        foreach (var status in Enum.GetNames<ServiceOrderStatus>())
            Assert.Contains($"'{status}'", sql);
        Assert.Contains("'Unknown'", sql);
    }

    [Theory]
    [InlineData(typeof(ServiceOrder), nameof(ServiceOrder.Status))]
    [InlineData(typeof(ServiceOrderHistory), nameof(ServiceOrderHistory.StatusName))]
    [InlineData(typeof(Vehicle), nameof(Vehicle.Category))]
    [InlineData(typeof(Part), nameof(Part.Kind))]
    public void Enum_text_columns_should_have_a_bounded_length(Type entity, string property)
    {
        using var context = CreateNpgsqlContext();

        Assert.Equal(30, context.Model.FindEntityType(entity)!.FindProperty(property)!.GetMaxLength());
    }

    private static AppDbContext CreateNpgsqlContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=test;Username=test;Password=test")
            .Options);

    private static IIndex FindIndex(AppDbContext context, Type entity, params string[] properties) =>
        Assert.Single(context.Model.FindEntityType(entity)!.GetIndexes(),
            index => index.Properties.Select(property => property.Name).SequenceEqual(properties));

    private static IForeignKey FindForeignKey(AppDbContext context, Type dependent, Type principal) =>
        Assert.Single(context.Model.FindEntityType(dependent)!.GetForeignKeys(),
            foreignKey => foreignKey.PrincipalEntityType.ClrType == principal);

    private static IModel DesignTimeModel(AppDbContext context) =>
        context.GetService<IDesignTimeModel>().Model;

    private static string FindCheckConstraintSql(AppDbContext context, Type entity, string constraintName) =>
        DesignTimeModel(context).FindEntityType(entity)!.GetCheckConstraints()
            .Single(constraint => constraint.Name == constraintName).Sql;
}
