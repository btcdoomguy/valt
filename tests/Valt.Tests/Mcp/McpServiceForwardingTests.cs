using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using NUnit.Framework;
using Valt.App;
using Valt.Infra.Mcp.Server;
using Valt.Infra.Mcp.Tools;

namespace Valt.Tests.Mcp;

[TestFixture]
public class McpServiceForwardingTests : IntegrationTest
{
    [OneTimeSetUp]
    public void AddApplicationLayer()
    {
        _serviceCollection.AddValtApp();
        RebuildServiceProvider();
    }

    [Test]
    public void ForwardServicesFromMainApp_ResolvesAllMcpServerToolServiceDependencies()
    {
        var mcpServerService = _serviceProvider.GetRequiredService<McpServerService>();
        var forwardMethod = typeof(McpServerService).GetMethod(
            "ForwardServicesFromMainApp",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(forwardMethod, Is.Not.Null);

        var mcpServices = new ServiceCollection();
        forwardMethod!.Invoke(mcpServerService, [mcpServices]);

        using var mcpProvider = mcpServices.BuildServiceProvider();

        var toolTypes = typeof(AssetTools).Assembly
            .GetTypes()
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
            .ToList();

        Assert.That(toolTypes, Is.Not.Empty);

        var checkedDependencies = new HashSet<Type>();
        var missingDependencies = new List<string>();

        foreach (var toolType in toolTypes)
        {
            var toolMethods = toolType
                .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance)
                .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null);

            foreach (var method in toolMethods)
            {
                foreach (var param in method.GetParameters())
                {
                    var paramType = param.ParameterType;
                    var isServiceParameter = paramType.IsInterface ||
                                             (paramType.IsClass &&
                                              paramType != typeof(string) &&
                                              paramType != typeof(CancellationToken));

                    if (!isServiceParameter)
                    {
                        continue;
                    }

                    checkedDependencies.Add(paramType);
                    if (mcpProvider.GetService(paramType) is null)
                    {
                        missingDependencies.Add($"{toolType.Name}.{method.Name} -> {paramType.FullName} ({param.Name})");
                    }
                }
            }
        }

        Assert.That(checkedDependencies, Is.Not.Empty);
        Assert.That(missingDependencies, Is.Empty,
            $"Missing forwarded DI services in McpServerService.ForwardServicesFromMainApp():\n{string.Join("\n", missingDependencies)}");
    }
}
