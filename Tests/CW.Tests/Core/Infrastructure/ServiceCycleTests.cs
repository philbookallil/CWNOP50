using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Nop.Core;
using Nop.Plugin.CW.Core.Infrastructure;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.Infrastructure;

/// <summary>
/// No service needs itself, directly or through the services it asks for. Such a circle builds, and only fails when the
/// site first resolves the service. A dependency asked for as Lazy is resolved later and closes no circle.
/// </summary>
/// <remarks>
/// Most circles go through nop's services too. nop's class for an interface CW.Core does not replace is found by its
/// name (IOrderService, OrderService), which is how nop names them.
/// </remarks>
[TestFixture]
public class ServiceCycleTests
{
    private static Dictionary<Type, Type> Implementations()
    {
        var implementations = new Dictionary<Type, Type>();

        var nopTypes = new[] { typeof(IWorkContext), typeof(Nop.Data.IRepository<>), typeof(IOrderService), typeof(Nop.Web.Framework.WebWorkContext), typeof(Nop.Web.Factories.IShoppingCartModelFactory) }
            .SelectMany(type => type.Assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false });

        foreach (var type in nopTypes)
            foreach (var contract in type.GetInterfaces().Where(contract => contract.Name == $"I{type.Name}"))
                implementations.TryAdd(contract.IsGenericType ? contract.GetGenericTypeDefinition() : contract, type);

        implementations[typeof(IWorkContext)] = typeof(Nop.Web.Framework.WebWorkContext);
        implementations[typeof(IStoreContext)] = typeof(Nop.Web.Framework.WebStoreContext);

        var services = new ServiceCollection();
        new NopStartup().ConfigureServices(services, null!);

        //the last registration of a service is the one resolved
        foreach (var descriptor in services.Where(descriptor => descriptor.ImplementationType != null))
            implementations[descriptor.ServiceType] = descriptor.ImplementationType!;

        return implementations;
    }

    [Test]
    public void No_service_needs_itself()
    {
        var implementations = Implementations();
        var circles = new List<string>();
        var done = new HashSet<Type>();
        var path = new List<Type>();

        void Follow(Type service)
        {
            var key = service.IsGenericType && !implementations.ContainsKey(service) ? service.GetGenericTypeDefinition() : service;

            if (!implementations.TryGetValue(key, out var implementation) || done.Contains(implementation))
                return;

            if (path.Contains(implementation))
            {
                circles.Add(string.Join(" > ", path.SkipWhile(type => type != implementation).Append(implementation).Select(type => type.Name)));
                return;
            }

            path.Add(implementation);

            foreach (var parameter in implementation.GetConstructors().MaxBy(constructor => constructor.GetParameters().Length)?.GetParameters() ?? [])
                Follow(parameter.ParameterType);

            path.RemoveAt(path.Count - 1);
            done.Add(implementation);
        }

        foreach (var service in implementations.Keys)
            Follow(service);

        circles.Should().BeEmpty();
        done.Should().Contain([typeof(OrderService), typeof(Nop.Web.Framework.WebWorkContext)], "nop's own services are followed too");
    }
}
