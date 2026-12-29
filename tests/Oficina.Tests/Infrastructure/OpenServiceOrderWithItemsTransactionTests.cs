using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Oficina.Application.Budgets;
using Oficina.Application.Budgets.UseCases;
using Oficina.Application.Notifications;
using Oficina.Application.Notifications.UseCases;
using Oficina.Application.ServiceOrders;
using Oficina.Application.ServiceOrders.UseCases;
using Oficina.Domain.Budget;
using Oficina.Domain.Parts;
using Oficina.Domain.Stocks;
using Oficina.Domain.WorkshopServices;
using Oficina.Infrastructure.Persistence;

namespace Oficina.Tests.Infrastructure;

public sealed class OpenServiceOrderWithItemsTransactionTests : IAsyncLifetime
{
    private const int StockQuantity = 8;
    private const int UsedQuantity = 2;

    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=True");
    private Guid _partId;
    private Guid _workshopServiceId;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();

        var part = Part.Create("Pastilha", "PST-0002", 50m);
        var workshopService = WorkshopService.Create("Revisão", "Revisão geral", 100m, 30);
        context.AddRange(part, workshopService, StockPart.Create(part.Id, StockQuantity));
        await context.SaveChangesAsync();

        _partId = part.Id;
        _workshopServiceId = workshopService.Id;
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    [Fact]
    public async Task Opening_should_persist_everything()
    {
        var sender = await OpenAsync();

        await AssertStateAsync(expectedRecords: 1, expectedStock: StockQuantity - UsedQuantity);
        Assert.Equal(1, sender.OpenedEmails);
    }

    [Fact]
    public async Task Opening_should_persist_nothing_and_accept_a_retry_when_the_budget_creation_fails()
    {
        var sender = new CountingEmailSender();

        await Assert.ThrowsAsync<IOException>(() => OpenAsync(sender, failBudgetCreation: true));

        await AssertStateAsync(expectedRecords: 0, expectedStock: StockQuantity);
        Assert.Equal(0, sender.OpenedEmails);

        await OpenAsync(sender);

        await AssertStateAsync(expectedRecords: 1, expectedStock: StockQuantity - UsedQuantity);
        Assert.Equal(1, sender.OpenedEmails);
    }

    private async Task<CountingEmailSender> OpenAsync(CountingEmailSender? sender = null, bool failBudgetCreation = false)
    {
        sender ??= new CountingEmailSender();
        await using var context = CreateContext();
        var orders = new ServiceOrderRepository(context);
        var parts = new PartRepository(context);
        var workshopServices = new WorkshopServiceRepository(context);
        var openBudget = new OpenBudgetFromServiceOrderUseCase(
            new SqliteBudgetRepository(context, failBudgetCreation),
            orders,
            parts,
            workshopServices,
            new BudgetFactory());
        var useCase = new OpenServiceOrderWithItemsUseCase(
            orders,
            new CustomerRepository(context),
            new VehicleRepository(context),
            parts,
            workshopServices,
            new StockPartRepository(context),
            new ServiceOrderHistoryRepository(context),
            openBudget,
            new SendServiceOrderOpenedEmailUseCase(sender, NullLogger<SendServiceOrderOpenedEmailUseCase>.Instance),
            new UnitOfWork(context));

        await useCase.ExecuteAsync(
            new OpenServiceOrderWithItemsRequest(
                new OpenServiceOrderWithItemsCustomerRequest("52998224725", "Cliente", "cliente@example.com", "11999990000"),
                new OpenServiceOrderWithItemsVehicleRequest("DEF5G67", "Yamaha", "Fazer", 2019),
                "Revisão",
                [_workshopServiceId],
                [new OpenServiceOrderWithItemsPartRequest(_partId, UsedQuantity)]),
            CancellationToken.None);
        return sender;
    }

    private async Task AssertStateAsync(int expectedRecords, int expectedStock)
    {
        await using var context = CreateContext();

        Assert.Equal(expectedRecords, await context.Customers.CountAsync());
        Assert.Equal(expectedRecords, await context.Vehicles.CountAsync());
        Assert.Equal(expectedRecords, await context.ServiceOrders.CountAsync());
        Assert.Equal(expectedRecords, await context.Budgets.CountAsync());
        Assert.Equal(expectedRecords > 0, await context.ServiceOrderHistories.AnyAsync());
        Assert.Equal(expectedStock, (await context.StockParts.SingleAsync()).Quantity);
    }

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    private sealed class SqliteBudgetRepository(AppDbContext context, bool failAdd) : IBudgetRepository
    {
        private readonly BudgetRepository _inner = new(context);

        public Task<List<Budget>> ListAsync(CancellationToken cancellationToken) => _inner.ListAsync(cancellationToken);

        public Task<Budget?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            _inner.GetByIdAsync(id, cancellationToken);

        public Task<Budget?> GetByServiceOrderIdAsync(Guid serviceOrderId, CancellationToken cancellationToken) =>
            _inner.GetByServiceOrderIdAsync(serviceOrderId, cancellationToken);

        public Task AddAsync(Budget budget, CancellationToken cancellationToken) =>
            failAdd ? throw new IOException("Database unavailable.") : _inner.AddAsync(budget, cancellationToken);

        public Task UpdateAsync(Budget budget, CancellationToken cancellationToken) =>
            _inner.UpdateAsync(budget, cancellationToken);
    }

    private sealed class CountingEmailSender : INotificationEmailSender
    {
        public int OpenedEmails { get; private set; }

        public Task SendServiceOrderOpenedAsync(ServiceOrderOpenedEmail email, CancellationToken cancellationToken)
        {
            OpenedEmails++;
            return Task.CompletedTask;
        }

        public Task SendServiceOrderStatusAsync(ServiceOrderStatusEmail context, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SendEmailAsync(SendEmailNotificationRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SendBudgetAwaitingApprovalAsync(
            string customerName,
            string customerEmail,
            string customerDocument,
            BudgetResponse budget,
            CancellationToken cancellationToken,
            ServiceOrderStatusEmail? context = null) => throw new NotSupportedException();

        public Task SendVehicleReadyForPickupAsync(
            string customerName,
            string customerEmail,
            string vehiclePlate,
            string vehicleBrand,
            string vehicleModel,
            int vehicleYear,
            CancellationToken cancellationToken,
            ServiceOrderStatusEmail? context = null) => throw new NotSupportedException();
    }
}
