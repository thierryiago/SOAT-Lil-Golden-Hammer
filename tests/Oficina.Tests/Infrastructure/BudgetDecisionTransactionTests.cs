using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Oficina.Application.Budgets;
using Oficina.Application.Budgets.UseCases;
using Oficina.Application.Budgets.UseCases.Queries;
using Oficina.Application.Common;
using Oficina.Application.Notifications;
using Oficina.Application.ServiceOrders;
using Oficina.Application.ServiceOrders.UseCases;
using Oficina.Domain.Budget;
using Oficina.Domain.Customers;
using Oficina.Domain.Parts;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.Stocks;
using Oficina.Domain.Vehicles;
using Oficina.Domain.WorkshopServices;
using Oficina.Infrastructure.Persistence;

namespace Oficina.Tests.Infrastructure;

public sealed class BudgetDecisionTransactionTests : IAsyncLifetime
{
    private const int StockQuantity = 8;
    private const int UsedQuantity = 2;

    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=True");
    private Guid _orderId;
    private Guid _budgetId;
    private Guid _partId;
    private Guid _workshopServiceId;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
        await SeedOrderAwaitingApprovalAsync(context);
    }

    public async Task DisposeAsync() => await _connection.DisposeAsync();

    [Theory]
    [InlineData(true, ServiceOrderStatus.InExecution, StockQuantity)]
    [InlineData(false, ServiceOrderStatus.Rejected, StockQuantity + UsedQuantity)]
    public async Task Decision_should_persist_everything(bool approved, ServiceOrderStatus expectedStatus, int expectedStock)
    {
        var sender = await DecideAsync(approved);

        await AssertStateAsync(expectedStatus, approved, expectedStock, expectedHistory: 1);
        Assert.Equal(1, sender.StatusEmails);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decision_should_persist_nothing_and_accept_a_retry_when_the_budget_update_fails(bool approved)
    {
        var sender = new CountingEmailSender();

        await Assert.ThrowsAsync<IOException>(() => DecideAsync(approved, sender, failBudgetUpdate: true));

        await AssertStateAsync(ServiceOrderStatus.AwaitingApproval, null, StockQuantity, expectedHistory: 0);
        Assert.Equal(0, sender.StatusEmails);

        await DecideAsync(approved, sender);

        await AssertStateAsync(
            approved ? ServiceOrderStatus.InExecution : ServiceOrderStatus.Rejected,
            approved,
            approved ? StockQuantity : StockQuantity + UsedQuantity,
            expectedHistory: 1);
        Assert.Equal(1, sender.StatusEmails);
    }

    [Theory]
    [InlineData(true, false, ServiceOrderStatus.InExecution, StockQuantity)]
    [InlineData(true, true, ServiceOrderStatus.InExecution, StockQuantity)]
    [InlineData(false, true, ServiceOrderStatus.Rejected, StockQuantity + UsedQuantity)]
    [InlineData(false, false, ServiceOrderStatus.Rejected, StockQuantity + UsedQuantity)]
    public async Task Simultaneous_decisions_should_keep_only_the_first_one(
        bool first, bool second, ServiceOrderStatus expectedStatus, int expectedStock)
    {
        var sender = new CountingEmailSender();

        await Assert.ThrowsAsync<ConflictException>(() =>
            DecideAsync(second, sender, afterOrderRead: () => DecideAsync(first, sender)));

        await AssertStateAsync(expectedStatus, first, expectedStock, expectedHistory: 1);
        Assert.Equal(1, sender.StatusEmails);
    }

    [Fact]
    public async Task Item_change_that_loses_to_a_decision_should_not_reserve_stock()
    {
        await using var context = CreateContext();
        var update = CreateUpdateUseCase(context, () => DecideAsync(approved: true));

        await Assert.ThrowsAsync<ConflictException>(() => update.ExecuteAsync(
            new UpdateServiceOrderRequest(_orderId, Parts: [new AddPartToServiceOrderRequest(_partId, UsedQuantity + 3)]),
            CancellationToken.None));

        await AssertStateAsync(ServiceOrderStatus.InExecution, true, StockQuantity, expectedHistory: 1);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Decision_should_not_reach_a_newer_budget_version(bool approved, bool replacedBeforeOrderRead)
    {
        var sender = new CountingEmailSender();

        await Assert.ThrowsAsync<ConflictException>(() => DecideAsync(
            approved,
            sender,
            afterOrderRead: replacedBeforeOrderRead ? null : ApproveAndReplaceBudgetAsync,
            afterBudgetRead: replacedBeforeOrderRead ? ApproveAndReplaceBudgetAsync : null));

        await AssertStateAsync(ServiceOrderStatus.AwaitingApproval, true, StockQuantity, expectedHistory: 2);
        await using var context = CreateContext();
        Assert.Null((await context.Budgets.SingleAsync(budget => budget.Id != _budgetId)).IsApproved);
        Assert.Equal(0, sender.StatusEmails);
    }

    private async Task ApproveAndReplaceBudgetAsync()
    {
        await DecideAsync(approved: true);
        await using var context = CreateContext();
        await CreateUpdateUseCase(context).ExecuteAsync(
            new UpdateServiceOrderRequest(_orderId, WorkshopServiceIds: [_workshopServiceId]),
            CancellationToken.None);
    }

    private static UpdateServiceOrderUseCase CreateUpdateUseCase(AppDbContext context, Func<Task>? afterOrderRead = null)
    {
        var orders = new InterleavedOrderRepository(context, afterOrderRead);
        var parts = new PartRepository(context);
        var workshopServices = new WorkshopServiceRepository(context);
        return new UpdateServiceOrderUseCase(
            orders,
            parts,
            workshopServices,
            new StockPartRepository(context),
            new ServiceOrderHistoryRepository(context),
            new OpenBudgetFromServiceOrderUseCase(
                new BudgetRepository(context), orders, parts, workshopServices, new BudgetFactory()),
            new ServiceOrderStatusNotifier(
                new CustomerRepository(context),
                new VehicleRepository(context),
                new CountingEmailSender(),
                NullLogger<ServiceOrderStatusNotifier>.Instance),
            new UnitOfWork(context));
    }

    private async Task<CountingEmailSender> DecideAsync(
        bool approved,
        CountingEmailSender? sender = null,
        bool failBudgetUpdate = false,
        Func<Task>? afterOrderRead = null,
        Func<Task>? afterBudgetRead = null)
    {
        sender ??= new CountingEmailSender();
        await using var context = CreateContext();
        var orders = new InterleavedOrderRepository(context, afterOrderRead);
        var history = new ServiceOrderHistoryRepository(context);
        var budgets = new SqliteBudgetRepository(context, failBudgetUpdate);
        var setBudgetApproval = new SetBudgetApprovalByServiceOrderUseCase(budgets);
        var notifier = new ServiceOrderStatusNotifier(
            new CustomerRepository(context),
            new VehicleRepository(context),
            sender,
            NullLogger<ServiceOrderStatusNotifier>.Instance);
        var unitOfWork = new UnitOfWork(context);
        var decideBudget = new DecideBudgetUseCase(
            new ApproveServiceOrderUseCase(orders, history, setBudgetApproval, notifier, unitOfWork),
            new CancelServiceOrderUseCase(
                orders, history, setBudgetApproval, new StockPartRepository(context), notifier, unitOfWork));

        var budget = await new GetBudgetByIdUseCase(budgets).GetByIdAsync(_budgetId, CancellationToken.None);
        if (afterBudgetRead is not null)
        {
            await afterBudgetRead();
        }

        await decideBudget.ExecuteAsync(budget!, approved, CancellationToken.None);
        return sender;
    }

    private async Task AssertStateAsync(
        ServiceOrderStatus expectedStatus, bool? expectedApproval, int expectedStock, int expectedHistory)
    {
        await using var context = CreateContext();

        Assert.Equal(expectedStatus, (await context.ServiceOrders.SingleAsync(order => order.Id == _orderId)).Status);
        Assert.Equal(expectedApproval, (await context.Budgets.SingleAsync(budget => budget.Id == _budgetId)).IsApproved);
        Assert.Equal(expectedStock, (await context.StockParts.SingleAsync()).Quantity);
        Assert.Equal(expectedHistory, await context.ServiceOrderHistories.CountAsync());
    }

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    private async Task SeedOrderAwaitingApprovalAsync(AppDbContext context)
    {
        var customer = Customer.Create("Cliente", "cliente@example.com", "11999990000", "52998224725");
        var vehicle = Vehicle.Create(customer.Id, "DEF5G67", "Yamaha", "Fazer", 2019, EnumVehicleCategory.Motorcycle);
        var part = Part.Create("Pastilha", "PST-0002", 50m);
        var workshopService = WorkshopService.Create("Revisão", "Revisão geral", 100m, 30);
        var order = ServiceOrder.Open(customer.Id, vehicle.Id, "Revisão");
        context.AddRange(customer, vehicle, part, workshopService, order, StockPart.Create(part.Id, StockQuantity));
        context.Add(ServiceOrderPart.Create(part.Id, order.Id, UsedQuantity));
        context.Entry(order).Property(entity => entity.Status).CurrentValue = ServiceOrderStatus.AwaitingApproval;

        var budgetId = Guid.NewGuid();
        context.Add(Budget.Open(
            budgetId,
            customer.Id,
            order.Id,
            [BudgetParts.Create(budgetId, part.Id, part.Name, part.UnitPrice, UsedQuantity)],
            [BudgetWorkshopServices.Create(budgetId, workshopService.Id, workshopService.Name, workshopService.UnitPrice)]));
        await context.SaveChangesAsync();

        _orderId = order.Id;
        _budgetId = budgetId;
        _partId = part.Id;
        _workshopServiceId = workshopService.Id;
    }

    private sealed class InterleavedOrderRepository(AppDbContext context, Func<Task>? afterRead) : IServiceOrderRepository
    {
        private readonly ServiceOrderRepository _inner = new(context);

        public Task<List<ServiceOrder>> ListAsync(CancellationToken cancellationToken) => _inner.ListAsync(cancellationToken);

        public Task<List<ServiceOrder>> ListByStatusAsync(CancellationToken cancellationToken) =>
            _inner.ListByStatusAsync(cancellationToken);

        public Task<List<ServiceOrder>> ListSchedulesAsync(CancellationToken cancellationToken) =>
            _inner.ListSchedulesAsync(cancellationToken);

        public Task<List<ServiceOrder>> ListSchedulesByDateAsync(DateTimeOffset date, CancellationToken cancellationToken) =>
            _inner.ListSchedulesByDateAsync(date, cancellationToken);

        public Task<List<ServiceOrder>> ListByCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
            _inner.ListByCustomerAsync(customerId, cancellationToken);

        public async Task<ServiceOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        {
            var order = await _inner.GetByIdAsync(id, cancellationToken);
            if (afterRead is not null)
            {
                await afterRead();
            }

            return order;
        }

        public Task AddAsync(ServiceOrder serviceOrder, CancellationToken cancellationToken) =>
            _inner.AddAsync(serviceOrder, cancellationToken);

        public Task UpdateAsync(
            ServiceOrder serviceOrder,
            IReadOnlyCollection<ServiceOrderPart> newParts,
            IReadOnlyCollection<ServiceOrderWorkshop> newWorkshopServices,
            CancellationToken cancellationToken) =>
            _inner.UpdateAsync(serviceOrder, newParts, newWorkshopServices, cancellationToken);
    }

    private sealed class SqliteBudgetRepository(AppDbContext context, bool failUpdate) : IBudgetRepository
    {
        private readonly BudgetRepository _inner = new(context);

        public Task<List<Budget>> ListAsync(CancellationToken cancellationToken) => _inner.ListAsync(cancellationToken);

        public Task<Budget?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            _inner.GetByIdAsync(id, cancellationToken);

        public async Task<Budget?> GetByServiceOrderIdAsync(Guid serviceOrderId, CancellationToken cancellationToken) =>
            (await context.Budgets
                .Where(budget => budget.ServiceOrderId == serviceOrderId)
                .ToListAsync(cancellationToken))
            .MaxBy(budget => budget.CreatedAt);

        public Task AddAsync(Budget budget, CancellationToken cancellationToken) => _inner.AddAsync(budget, cancellationToken);

        public Task UpdateAsync(Budget budget, CancellationToken cancellationToken) =>
            failUpdate ? throw new IOException("Database unavailable.") : _inner.UpdateAsync(budget, cancellationToken);
    }

    private sealed class CountingEmailSender : INotificationEmailSender
    {
        public int StatusEmails { get; private set; }

        public Task SendServiceOrderStatusAsync(ServiceOrderStatusEmail context, CancellationToken cancellationToken)
        {
            StatusEmails++;
            return Task.CompletedTask;
        }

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

        public Task SendServiceOrderOpenedAsync(ServiceOrderOpenedEmail email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
