using Oficina.Api.ContractTests.Infrastructure;
using Oficina.Application.Customers;
using Oficina.Application.ServiceOrders;
using Oficina.Application.Vehicles;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Xunit.Abstractions;

namespace Oficina.Api.ContractTests.Domains;

public sealed class ServiceOrderTrackingTests(OficinaApiFactory factory, ITestOutputHelper output)
    : IClassFixture<OficinaApiFactory>
{
    private static int _documentCounter;

    [Fact]
    public async Task Track_should_return_the_customer_own_order_with_a_customer_token()
    {
        var ctx = await OpenOrderForCustomerAsync();

        using var client = ClientWith(TestTokens.Customer(ctx.CustomerId));
        var response = await client.GetAsync($"/api/v1/service-orders/{ctx.OrderId}/track");
        Log("Track own order with the customer token", response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tracking = (await response.Content.ReadFromJsonAsync<ServiceOrderTrackingResponse>())!;
        Assert.Equal(ctx.OrderId, tracking.Id);
    }

    [Fact]
    public async Task Track_should_be_forbidden_for_another_customer_order()
    {
        var ctx = await OpenOrderForCustomerAsync();

        using var client = ClientWith(TestTokens.Customer(Guid.NewGuid()));
        var response = await client.GetAsync($"/api/v1/service-orders/{ctx.OrderId}/track");
        Log("Track an order that belongs to another customer", response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Track_should_return_not_found_for_unknown_order_id()
    {
        using var client = ClientWith(TestTokens.Customer(Guid.NewGuid()));
        var response = await client.GetAsync($"/api/v1/service-orders/{Guid.NewGuid()}/track");
        Log("Track an order id that does not exist", response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Track_should_require_a_token()
    {
        var ctx = await OpenOrderForCustomerAsync();

        using var anonymousClient = factory.CreateClient();
        var response = await anonymousClient.GetAsync($"/api/v1/service-orders/{ctx.OrderId}/track");
        Log("Track without an Authorization header", response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Track_should_return_any_order_with_an_admin_token()
    {
        var ctx = await OpenOrderForCustomerAsync();

        using var client = ClientWith(TestTokens.Admin());
        var response = await client.GetAsync($"/api/v1/service-orders/{ctx.OrderId}/track");
        Log("Track any order with the admin token", response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Track_by_document_should_list_only_the_customer_own_orders_and_ignore_the_document()
    {
        var own = await OpenOrderForCustomerAsync();
        var other = await OpenOrderForCustomerAsync();

        using var client = ClientWith(TestTokens.Customer(own.CustomerId));
        var response = await client.GetAsync($"/api/v1/service-orders/track?document={other.Document}");
        Log("Track by document with a customer token and another customer's document", response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var orders = (await response.Content.ReadFromJsonAsync<List<ServiceOrderTrackingSummaryResponse>>())!;
        Assert.Equal([own.OrderId], orders.Select(order => order.Id));
    }

    [Fact]
    public async Task Track_by_document_should_list_the_document_orders_with_an_admin_token()
    {
        var ctx = await OpenOrderForCustomerAsync();

        using var client = ClientWith(TestTokens.Admin());
        var response = await client.GetAsync($"/api/v1/service-orders/track?document={ctx.Document}");
        Log("Track by document with the admin token", response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var orders = (await response.Content.ReadFromJsonAsync<List<ServiceOrderTrackingSummaryResponse>>())!;
        Assert.Equal([ctx.OrderId], orders.Select(order => order.Id));
    }

    [Fact]
    public async Task Track_by_document_should_give_precedence_to_the_admin_role()
    {
        var ctx = await OpenOrderForCustomerAsync();
        var token = TestTokens.Create(
        [
            new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new Claim("role", "admin"),
            new Claim("role", "customer")
        ]);

        using var client = ClientWith(token);
        var response = await client.GetAsync($"/api/v1/service-orders/track?document={ctx.Document}");
        Log("Track by document with a token that has both roles", response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var orders = (await response.Content.ReadFromJsonAsync<List<ServiceOrderTrackingSummaryResponse>>())!;
        Assert.Equal([ctx.OrderId], orders.Select(order => order.Id));
    }

    [Fact]
    public async Task Track_by_document_should_require_the_document_with_an_admin_token()
    {
        using var client = ClientWith(TestTokens.Admin());
        var response = await client.GetAsync("/api/v1/service-orders/track");
        Log("Track by document with the admin token and no document", response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Track_by_document_should_be_forbidden_for_a_customer_token_without_a_customer_id()
    {
        using var client = ClientWith(TestTokens.CustomerWithSubject("not-a-customer-id"));
        var response = await client.GetAsync($"/api/v1/service-orders/track?document={TestDocuments.ValidCpf(1)}");
        Log("Track by document with a customer token whose subject is not a customer id", response);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Track_by_document_should_require_a_token()
    {
        using var anonymousClient = factory.CreateClient();
        var response = await anonymousClient.GetAsync($"/api/v1/service-orders/track?document={TestDocuments.ValidCpf(1)}");
        Log("Track by document without an Authorization header", response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed record TrackingContext(Guid CustomerId, Guid OrderId, string Document);

    private HttpClient ClientWith(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<TrackingContext> OpenOrderForCustomerAsync()
    {
        using var admin = ClientWith(TestTokens.Admin());
        var sequence = Interlocked.Increment(ref _documentCounter);
        var document = TestDocuments.ValidCpf(sequence);

        var customerResponse = await admin.PostAsJsonAsync("/api/v1/customers", new
        {
            name = "Tracking Customer",
            email = $"tracking.{sequence}@example.com",
            telephoneNumber = "+5511999990000",
            document
        });
        customerResponse.EnsureSuccessStatusCode();
        var customer = (await customerResponse.Content.ReadFromJsonAsync<CustomerResponse>())!;

        var vehicleResponse = await admin.PostAsJsonAsync("/api/v1/vehicles", new
        {
            customerId = customer.Id,
            plate = $"TRK{sequence:0000}",
            brand = "Fiat",
            model = "Uno",
            year = 2020,
            category = 1
        });
        vehicleResponse.EnsureSuccessStatusCode();
        var vehicle = (await vehicleResponse.Content.ReadFromJsonAsync<VehicleResponse>())!;

        var openResponse = await admin.PostAsJsonAsync("/api/v1/service-orders", new
        {
            customerId = customer.Id,
            vehicleId = vehicle.Id,
            description = "Order used to test the customer tracking endpoint"
        });
        openResponse.EnsureSuccessStatusCode();
        var order = (await openResponse.Content.ReadFromJsonAsync<ServiceOrderDetailResponse>())!;

        return new TrackingContext(customer.Id, order.Id, document);
    }

    private void Log(string scenario, HttpResponseMessage response) =>
        output.WriteLine($"[{scenario}] -> {(int)response.StatusCode} {response.StatusCode}");
}
