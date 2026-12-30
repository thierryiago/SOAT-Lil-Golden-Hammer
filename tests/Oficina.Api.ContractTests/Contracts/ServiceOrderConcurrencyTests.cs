using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Oficina.Api.ContractTests.Infrastructure;
using Oficina.Application.ServiceOrders;
using Oficina.Domain.ServiceOrders;
using Oficina.Infrastructure.Persistence;

namespace Oficina.Api.ContractTests.Contracts;

public sealed class ServiceOrderConcurrencyTests
{
    [Fact]
    public async Task Update_with_a_stale_status_returns_a_sanitized_conflict()
    {
        using var factory = new OficinaApiFactory();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(new StaleStatusInterceptor()))));
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Admin());

        var order = ServiceOrder.Open(Guid.NewGuid(), Guid.NewGuid(), "Private order description");
        using (var scope = app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.ServiceOrders.Add(order);
            await context.SaveChangesAsync();
        }

        using var response = await client.PutAsJsonAsync("/api/v1/service-orders",
            new UpdateServiceOrderRequest(order.Id, CheckList: "Private checklist"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("A ordem de serviço foi alterada por outra operação. Recarregue e tente novamente.", problem.Detail);
        Assert.DoesNotContain("Modified", problem.Detail);
    }

    private sealed class StaleStatusInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            foreach (var entry in eventData.Context!.ChangeTracker.Entries<ServiceOrder>()
                         .Where(entry => entry.State == EntityState.Modified))
            {
                entry.Property(order => order.Status).OriginalValue = ServiceOrderStatus.InDiagnosis;
            }

            return ValueTask.FromResult(result);
        }
    }
}
