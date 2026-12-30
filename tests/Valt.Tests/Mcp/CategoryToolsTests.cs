using LiteDB;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;
using Valt.App;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.Infra.Mcp.Notifications;
using Valt.Infra.Mcp.Tools.Budget;
using Valt.Tests.Builders;

namespace Valt.Tests.Mcp;

[TestFixture]
public class CategoryToolsTests : IntegrationTest
{
    private IQueryDispatcher _queryDispatcher = null!;
    private ICommandDispatcher _commandDispatcher = null!;
    private INotificationPublisher _mockPublisher = null!;

    [OneTimeSetUp]
    public void AddApplicationLayer()
    {
        _serviceCollection.AddValtApp();
        RebuildServiceProvider();
    }

    [SetUp]
    public new void SetUp()
    {
        _queryDispatcher = _serviceProvider.GetRequiredService<IQueryDispatcher>();
        _commandDispatcher = _serviceProvider.GetRequiredService<ICommandDispatcher>();
        _mockPublisher = Substitute.For<INotificationPublisher>();

        _localDatabase.GetCategories().DeleteAll();
        _localDatabase.GetTransactions().DeleteAll();
    }

    [Test]
    public async Task GetCategory_WhenExists_ReturnsCategoryDto_AndDoesNotPublishNotification()
    {
        var category = CategoryBuilder.ACategory()
            .WithName("Food")
            .Build();
        _localDatabase.GetCategories().Insert(category);

        var result = await CategoryTools.GetCategory(_queryDispatcher, category.Id.ToString());

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.Id, Is.EqualTo(category.Id.ToString()));
            Assert.That(result.Name, Is.EqualTo("Food"));
        });
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task GetCategory_WhenNotFoundOrInvalidId_ReturnsNull()
    {
        var missingResult = await CategoryTools.GetCategory(_queryDispatcher, ObjectId.NewObjectId().ToString());
        var invalidResult = await CategoryTools.GetCategory(_queryDispatcher, "not-a-valid-objectid");

        Assert.Multiple(() =>
        {
            Assert.That(missingResult, Is.Null);
            Assert.That(invalidResult, Is.Null);
        });
    }

    [Test]
    public async Task ChangeCategoryParent_ReparentsRootUnderAnotherRoot_AndPublishesNotification()
    {
        var parent = CategoryBuilder.ACategory().WithName("Transport").Build();
        var child = CategoryBuilder.ACategory().WithName("Fuel").Build();
        _localDatabase.GetCategories().Insert(parent);
        _localDatabase.GetCategories().Insert(child);

        var response = await CategoryTools.ChangeCategoryParent(
            _commandDispatcher,
            _mockPublisher,
            child.Id.ToString(),
            parent.Id.ToString());

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var updated = await CategoryTools.GetCategory(_queryDispatcher, child.Id.ToString());
        Assert.That(updated, Is.Not.Null);
        Assert.That(updated!.ParentId, Is.EqualTo(parent.Id.ToString()));
    }

    [Test]
    public async Task ChangeCategoryParent_WithNullOrEmptyParent_PromotesSubcategoryToRoot_AndPublishesNotification()
    {
        var parent = CategoryBuilder.ACategory().WithName("Housing").Build();
        _localDatabase.GetCategories().Insert(parent);
        var child = CategoryBuilder.ACategory().WithName("Utilities").Build();
        child.ParentId = parent.Id;
        _localDatabase.GetCategories().Insert(child);

        var response = await CategoryTools.ChangeCategoryParent(
            _commandDispatcher,
            _mockPublisher,
            child.Id.ToString(),
            "");

        Assert.That(response, Does.Not.StartWith("Error:"));
        await _mockPublisher.Received(1).PublishAsync(Arg.Any<McpDataChangedNotification>());

        var updated = await CategoryTools.GetCategory(_queryDispatcher, child.Id.ToString());
        Assert.That(updated, Is.Not.Null);
        Assert.That(updated!.ParentId, Is.Null);
    }

    [Test]
    public async Task ChangeCategoryParent_WhenMissingCategory_ReturnsError_AndDoesNotPublishNotification()
    {
        var response = await CategoryTools.ChangeCategoryParent(
            _commandDispatcher,
            _mockPublisher,
            ObjectId.NewObjectId().ToString(),
            null);

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task ChangeCategoryParent_WhenSelfParented_ReturnsError_AndDoesNotPublishNotification()
    {
        var category = CategoryBuilder.ACategory().WithName("Dining").Build();
        _localDatabase.GetCategories().Insert(category);

        var response = await CategoryTools.ChangeCategoryParent(
            _commandDispatcher,
            _mockPublisher,
            category.Id.ToString(),
            category.Id.ToString());

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }

    [Test]
    public async Task ChangeCategoryParent_WhenParentHasChildren_ReturnsError_AndDoesNotPublishNotification()
    {
        var root = CategoryBuilder.ACategory().WithName("Root").Build();
        var parentWithChild = CategoryBuilder.ACategory().WithName("Parent").Build();
        _localDatabase.GetCategories().Insert(root);
        _localDatabase.GetCategories().Insert(parentWithChild);
        var grandchild = CategoryBuilder.ACategory().WithName("Grandchild").Build();
        grandchild.ParentId = parentWithChild.Id;
        _localDatabase.GetCategories().Insert(grandchild);

        var response = await CategoryTools.ChangeCategoryParent(
            _commandDispatcher,
            _mockPublisher,
            parentWithChild.Id.ToString(),
            root.Id.ToString());

        Assert.That(response, Does.StartWith("Error:"));
        await _mockPublisher.DidNotReceive().PublishAsync(Arg.Any<McpDataChangedNotification>());
    }
}
