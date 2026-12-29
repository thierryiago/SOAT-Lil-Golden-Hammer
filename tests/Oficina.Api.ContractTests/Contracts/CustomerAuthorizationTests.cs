using Oficina.Api.ContractTests.Infrastructure;
using Oficina.Application.Customers;
using Oficina.Application.ServiceOrders;
using Oficina.Application.Vehicles;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Oficina.Api.ContractTests.Contracts;

public sealed class CustomerAuthorizationTests(OficinaApiFactory factory) : IClassFixture<OficinaApiFactory>
{
    private const string AnyId = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";

    private static int _sequence;

    public static TheoryData<string, string> AdministrativeRoutes => new()
    {
        { "GET", "/api/v1/customers" },
        { "POST", "/api/v1/customers" },
        { "PUT", $"/api/v1/customers/{AnyId}" },
        { "DELETE", $"/api/v1/customers/{AnyId}" },
        { "GET", "/api/v1/service-orders" },
        { "GET", "/api/v1/service-orders/status" },
        { "POST", "/api/v1/service-orders" },
        { "POST", "/api/v1/service-orders/with-items" },
        { "PUT", "/api/v1/service-orders" },
        { "POST", $"/api/v1/service-orders/{AnyId}/approve" },
        { "POST", $"/api/v1/service-orders/{AnyId}/cancel" },
        { "POST", $"/api/v1/service-orders/{AnyId}/finalize" },
        { "POST", $"/api/v1/service-orders/{AnyId}/deliver" },
        { "GET", "/api/v1/vehicles" },
        { "GET", "/api/v1/mechanics" },
        { "GET", "/api/v1/parts" },
        { "GET", "/api/v1/stocks" },
        { "GET", "/api/v1/workshop-services" },
        { "GET", "/api/v1/budgets" },
        { "GET", $"/api/v1/budgets/{AnyId}" },
        { "POST", "/api/v1/notifications/email" },
        { "GET", "/api/v1/schedules" },
        { "GET", "/api/v1/service-order-history" },
        { "GET", "/api/v1/metrics/workshop-service/execution-time" }
    };

    [Fact]
    public async Task Customer_token_should_reach_its_own_customer_record()
    {
        var owner = await CreateCustomerWithOrderAsync();
        using var client = ClientWith(TestTokens.Customer(owner.CustomerId));

        var response = await client.GetAsync($"/api/v1/customers/{owner.CustomerId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var customer = await response.Content.ReadFromJsonAsync<CustomerResponse>();
        Assert.Equal(owner.CustomerId, customer!.Id);
    }

    [Fact]
    public async Task Customer_token_should_be_forbidden_from_another_customer_record()
    {
        var owner = await CreateCustomerWithOrderAsync();
        var other = await CreateCustomerWithOrderAsync();
        using var client = ClientWith(TestTokens.Customer(owner.CustomerId));

        var response = await client.GetAsync($"/api/v1/customers/{other.CustomerId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Customer_token_should_reach_its_own_service_order()
    {
        var owner = await CreateCustomerWithOrderAsync();
        using var client = ClientWith(TestTokens.Customer(owner.CustomerId));

        var response = await client.GetAsync($"/api/v1/service-orders/{owner.OrderId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<ServiceOrderDetailResponse>();
        Assert.Equal(owner.CustomerId, order!.CustomerId);
    }

    [Fact]
    public async Task Customer_token_should_be_forbidden_from_another_customer_service_order()
    {
        var owner = await CreateCustomerWithOrderAsync();
        var other = await CreateCustomerWithOrderAsync();
        using var client = ClientWith(TestTokens.Customer(owner.CustomerId));

        var response = await client.GetAsync($"/api/v1/service-orders/{other.OrderId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Customer_token_should_receive_not_found_for_an_unknown_service_order()
    {
        var owner = await CreateCustomerWithOrderAsync();
        using var client = ClientWith(TestTokens.Customer(owner.CustomerId));

        var response = await client.GetAsync($"/api/v1/service-orders/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Expired_customer_token_should_return_unauthorized()
    {
        var owner = await CreateCustomerWithOrderAsync();
        using var client = ClientWith(TestTokens.Customer(owner.CustomerId, validFromOffsetSeconds: -7200));

        var response = await client.GetAsync($"/api/v1/customers/{owner.CustomerId}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Customer_token_whose_subject_is_not_a_customer_id_should_be_forbidden()
    {
        var owner = await CreateCustomerWithOrderAsync();
        using var client = ClientWith(TestTokens.CustomerWithSubject("not-a-customer-id"));

        var customerResponse = await client.GetAsync($"/api/v1/customers/{owner.CustomerId}");
        var orderResponse = await client.GetAsync($"/api/v1/service-orders/{owner.OrderId}");

        Assert.Equal(HttpStatusCode.Forbidden, customerResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, orderResponse.StatusCode);
    }

    [Fact]
    public async Task Admin_token_should_reach_any_customer_record_and_service_order()
    {
        var owner = await CreateCustomerWithOrderAsync();
        using var client = ClientWith(TestTokens.Admin());

        var customerResponse = await client.GetAsync($"/api/v1/customers/{owner.CustomerId}");
        var orderResponse = await client.GetAsync($"/api/v1/service-orders/{owner.OrderId}");

        Assert.Equal(HttpStatusCode.OK, customerResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, orderResponse.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AdministrativeRoutes))]
    public async Task Customer_token_should_be_forbidden_from_administrative_routes(string method, string path)
    {
        using var client = ClientWith(TestTokens.Customer(Guid.NewGuid()));
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private HttpClient ClientWith(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<CustomerWithOrder> CreateCustomerWithOrderAsync()
    {
        var sequence = Interlocked.Increment(ref _sequence);
        using var admin = ClientWith(TestTokens.Admin());

        var customerResponse = await admin.PostAsJsonAsync("/api/v1/customers", new
        {
            name = $"Authorization Customer {sequence}",
            email = $"authorization.{sequence}@example.com",
            telephoneNumber = "+5511999990000",
            document = TestDocuments.ValidCpf(sequence + 700_000)
        });
        customerResponse.EnsureSuccessStatusCode();
        var customer = (await customerResponse.Content.ReadFromJsonAsync<CustomerResponse>())!;

        var vehicleResponse = await admin.PostAsJsonAsync("/api/v1/vehicles", new
        {
            customerId = customer.Id,
            plate = $"AUT{sequence:0000}",
            brand = "Fiat",
            model = "Uno",
            year = 2020,
            category = 1
        });
        vehicleResponse.EnsureSuccessStatusCode();
        var vehicle = (await vehicleResponse.Content.ReadFromJsonAsync<VehicleResponse>())!;

        var orderResponse = await admin.PostAsJsonAsync("/api/v1/service-orders", new
        {
            customerId = customer.Id,
            vehicleId = vehicle.Id,
            description = "Order used to test customer authorization"
        });
        orderResponse.EnsureSuccessStatusCode();
        var order = (await orderResponse.Content.ReadFromJsonAsync<ServiceOrderDetailResponse>())!;

        return new CustomerWithOrder(customer.Id, order.Id);
    }

    private sealed record CustomerWithOrder(Guid CustomerId, Guid OrderId);
}
