using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Oficina.Api.Authentication;
using Oficina.Api.Controllers;
using System.Reflection;

namespace Oficina.Tests.Api;

public sealed class AdministrativeRouteTests
{
    public static TheoryData<Type, string> VersionedControllers => new()
    {
        { typeof(CustomersController), "api/v1/customers" },
        { typeof(VehiclesController), "api/v1/vehicles" },
        { typeof(MechanicsController), "api/v1/mechanics" },
        { typeof(MetricsController), "api/v1/metrics" },
        { typeof(WorkshopServicesController), "api/v1/workshop-services" },
        { typeof(PartsController), "api/v1/parts" },
        { typeof(StocksController), "api/v1/stocks" },
        { typeof(ServiceOrdersController), "api/v1/service-orders" },
        { typeof(ServiceOrderHistoriesController), "api/v1/service-order-history" },
        { typeof(SchedulesController), "api/v1/schedules" },
        { typeof(BudgetsController), "api/v1/budgets" }
    };

    [Theory]
    [MemberData(nameof(VersionedControllers))]
    public void Administrative_controller_should_use_v1_prefix(Type controllerType, string expectedTemplate)
    {
        var route = Assert.Single(controllerType.GetCustomAttributes(typeof(RouteAttribute), true).Cast<RouteAttribute>());

        Assert.Equal(expectedTemplate, route.Template);
    }

    [Theory]
    [MemberData(nameof(VersionedControllers))]
    public void Administrative_controller_should_require_authorization(Type controllerType, string _)
    {
        Assert.NotEmpty(controllerType.GetCustomAttributes(typeof(AuthorizeAttribute), true));
        Assert.Empty(controllerType.GetCustomAttributes(typeof(AllowAnonymousAttribute), true));
    }

    [Theory]
    [MemberData(nameof(VersionedControllers))]
    public void Every_action_should_require_the_admin_policy_unless_explicitly_opened(Type controllerType, string _)
    {
        var classPolicies = Policies(controllerType);

        foreach (var action in Actions(controllerType))
        {
            var key = $"{controllerType.Name}.{action.Name}";
            var policies = classPolicies.Concat(Policies(action)).ToArray();

            if (CustomerActions.Contains(key))
            {
                Assert.Equal([AuthorizationPolicies.AdminOrCustomer], policies);
            }
            else if (AnonymousActions.Contains(key))
            {
                Assert.NotEmpty(action.GetCustomAttributes(typeof(AllowAnonymousAttribute), true));
            }
            else
            {
                Assert.True(policies.Contains(AuthorizationPolicies.Admin), $"{key} must require the {AuthorizationPolicies.Admin} policy.");
            }
        }
    }

    [Fact]
    public void Customer_and_anonymous_actions_should_exist()
    {
        var actions = VersionedControllers
            .Select(row => (Type)row[0])
            .SelectMany(controller => Actions(controller).Select(action => $"{controller.Name}.{action.Name}"))
            .ToHashSet();

        Assert.Subset(actions, CustomerActions.Concat(AnonymousActions).ToHashSet());
    }

    private static readonly string[] CustomerActions =
    [
        $"{nameof(CustomersController)}.{nameof(CustomersController.GetById)}",
        $"{nameof(ServiceOrdersController)}.{nameof(ServiceOrdersController.GetById)}"
    ];

    private static readonly string[] AnonymousActions =
    [
        $"{nameof(ServiceOrdersController)}.{nameof(ServiceOrdersController.Track)}",
        $"{nameof(ServiceOrdersController)}.{nameof(ServiceOrdersController.TrackByDocument)}"
    ];

    private static IEnumerable<MethodInfo> Actions(Type controllerType) =>
        controllerType
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttributes(typeof(HttpMethodAttribute), true).Length > 0);

    private static string[] Policies(MemberInfo member) =>
        member.GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .Select(attribute => attribute.Policy ?? string.Empty)
            .ToArray();
}
