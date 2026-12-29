using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Oficina.Application.Common;
using Oficina.Domain.Customers;
using Oficina.Domain.Parts;
using Oficina.Domain.ServiceOrderHistories;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.Stocks;
using Oficina.Domain.Vehicles;
using Oficina.Infrastructure.Persistence;
using System.Data.Common;

namespace Oficina.Tests.Infrastructure;

public sealed class DatabaseConstraintsTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=True");
    private AppDbContext _context = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _context = CreateContext();
        await _context.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Customer_document_should_be_unique()
    {
        _context.Customers.Add(Customer.Create("Maria", "maria@example.com", "11999990000", "11144477735"));
        await _context.SaveChangesAsync();

        await using var otherContext = CreateContext();
        otherContext.Customers.Add(Customer.Create("Outra Maria", "outra@example.com", "11999990001", "111.444.777-35"));

        await Assert.ThrowsAsync<DbUpdateException>(() => otherContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Vehicle_plate_should_be_unique()
    {
        var customer = await AddCustomerAsync();
        _context.Vehicles.Add(Vehicle.Create(customer.Id, "ABC1D23", "Honda", "Civic", 2020, EnumVehicleCategory.Car));
        await _context.SaveChangesAsync();

        await using var otherContext = CreateContext();
        otherContext.Vehicles.Add(Vehicle.Create(customer.Id, "abc1d23", "Fiat", "Uno", 2010, EnumVehicleCategory.Car));

        await Assert.ThrowsAsync<DbUpdateException>(() => otherContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Part_code_should_be_unique()
    {
        _context.Parts.Add(Part.Create("Filtro", "FLT-0001", 35m));
        await _context.SaveChangesAsync();

        await using var otherContext = CreateContext();
        otherContext.Parts.Add(Part.Create("Outro filtro", "FLT-0001", 40m));

        await Assert.ThrowsAsync<DbUpdateException>(() => otherContext.SaveChangesAsync());
    }

    [Fact]
    public async Task A_part_should_have_a_single_stock_record()
    {
        var part = await AddPartAsync();
        _context.StockParts.Add(StockPart.Create(part.Id, 1));
        await _context.SaveChangesAsync();

        await using var otherContext = CreateContext();
        otherContext.StockParts.Add(StockPart.Create(part.Id, 2));

        await Assert.ThrowsAsync<DbUpdateException>(() => otherContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Stock_quantity_should_never_be_negative()
    {
        var part = await AddPartAsync();
        var stock = StockPart.Create(part.Id, 3);
        _context.StockParts.Add(stock);
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<SqliteException>(() => _context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"StockParts\" SET \"Quantity\" = -1 WHERE \"Id\" = {stock.Id}"));
    }

    [Fact]
    public async Task Stock_should_refuse_a_change_based_on_a_stale_quantity()
    {
        var part = await AddPartAsync();
        _context.StockParts.Add(StockPart.Create(part.Id, 8));
        await _context.SaveChangesAsync();
        await using var firstContext = CreateContext();
        await using var secondContext = CreateContext();
        var first = await firstContext.StockParts.SingleAsync();
        var second = await secondContext.StockParts.SingleAsync();

        first.Release(2);
        await new StockPartRepository(firstContext).UpdateAsync(first, CancellationToken.None);
        second.Release(2);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            new StockPartRepository(secondContext).UpdateAsync(second, CancellationToken.None));
        Assert.IsType<DbUpdateConcurrencyException>(exception.InnerException);
        await using var verification = CreateContext();
        Assert.Equal(10, (await verification.StockParts.SingleAsync()).Quantity);
    }

    [Theory]
    [InlineData("40P01", typeof(ConflictException))]
    [InlineData("08006", typeof(InvalidOperationException))]
    public async Task Only_a_database_deadlock_should_be_reported_as_a_conflict(string sqlState, Type expectedException)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new FailingSaveInterceptor(sqlState))
            .Options;
        await using var context = new AppDbContext(options);

        await Assert.ThrowsAsync(expectedException, () => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_deadlock_conflict_should_keep_the_original_exception()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new FailingSaveInterceptor("40P01"))
            .Options;
        await using var context = new AppDbContext(options);

        var exception = await Assert.ThrowsAsync<ConflictException>(() => context.SaveChangesAsync());

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public async Task Service_order_status_should_be_one_of_the_known_statuses()
    {
        var order = await AddServiceOrderAsync();

        await Assert.ThrowsAsync<SqliteException>(() => _context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"ServiceOrders\" SET \"Status\" = 'Finalizada' WHERE \"Id\" = {order.Id}"));
    }

    [Fact]
    public async Task History_should_accept_the_unknown_placeholder_and_reject_free_text()
    {
        var order = await AddServiceOrderAsync();
        _context.ServiceOrderHistories.Add(ServiceOrderHistory.Create(order.Id, null));
        await _context.SaveChangesAsync();

        _context.ServiceOrderHistories.Add(ServiceOrderHistory.Create(order.Id, "Em análise"));

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task Part_referenced_by_stock_should_not_be_physically_deleted()
    {
        var part = await AddPartAsync();
        _context.StockParts.Add(StockPart.Create(part.Id, 1));
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<SqliteException>(() => _context.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM \"Parts\" WHERE \"Id\" = {part.Id}"));
    }

    [Fact]
    public async Task Customer_with_service_orders_should_not_be_physically_deleted()
    {
        var order = await AddServiceOrderAsync();

        await Assert.ThrowsAsync<SqliteException>(() => _context.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM \"Customers\" WHERE \"Id\" = {order.CustomerId}"));
    }

    [Fact]
    public async Task Deleting_a_service_order_should_delete_its_history()
    {
        var order = await AddServiceOrderAsync();
        _context.ServiceOrderHistories.Add(ServiceOrderHistory.Create(order.Id, nameof(ServiceOrderStatus.Received)));
        await _context.SaveChangesAsync();

        await _context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"ServiceOrders\" WHERE \"Id\" = {order.Id}");

        await using var verification = CreateContext();
        Assert.False(await verification.ServiceOrderHistories.AnyAsync(history => history.OrderServiceId == order.Id));
    }

    private sealed class FailingSaveInterceptor(string sqlState) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException(
                "Transient failure.",
                new DbUpdateException("Save failed.", new FakeDbException(sqlState)));
    }

    private sealed class FakeDbException(string sqlState) : DbException
    {
        public override string SqlState => sqlState;
    }

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    private async Task<Customer> AddCustomerAsync()
    {
        var customer = Customer.Create("Cliente", "cliente@example.com", "11999990000", "52998224725");
        _context.Customers.Add(customer);
        await _context.SaveChangesAsync();
        return customer;
    }

    private async Task<Part> AddPartAsync()
    {
        var part = Part.Create("Pastilha", "PST-0002", 89.90m);
        _context.Parts.Add(part);
        await _context.SaveChangesAsync();
        return part;
    }

    private async Task<ServiceOrder> AddServiceOrderAsync()
    {
        var customer = await AddCustomerAsync();
        var vehicle = Vehicle.Create(customer.Id, "DEF5G67", "Yamaha", "Fazer", 2019, EnumVehicleCategory.Motorcycle);
        _context.Vehicles.Add(vehicle);
        var order = ServiceOrder.Open(customer.Id, vehicle.Id, "Revisão");
        _context.ServiceOrders.Add(order);
        await _context.SaveChangesAsync();
        return order;
    }
}
