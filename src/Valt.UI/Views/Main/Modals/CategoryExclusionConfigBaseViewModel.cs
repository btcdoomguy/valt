using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.Input;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Budget.Categories.Queries.GetCategories;
using Valt.Infra.Modules.Configuration;
using Valt.UI.Base;

namespace Valt.UI.Views.Main.Modals;

public abstract partial class CategoryExclusionConfigBaseViewModel : ValtModalViewModel
{
    private readonly IQueryDispatcher _queryDispatcher = null!;
    private readonly IConfigurationManager _configurationManager = null!;

    /// <summary>
    /// All available categories
    /// </summary>
    public AvaloniaList<CategorySelectItem> AllCategories { get; } = new();

    /// <summary>
    /// Categories selected to be excluded
    /// </summary>
    public AvaloniaList<CategorySelectItem> ExcludedCategories { get; } = new();

    protected CategoryExclusionConfigBaseViewModel()
    {
        // Design-time constructor
    }

    protected CategoryExclusionConfigBaseViewModel(
        IQueryDispatcher queryDispatcher,
        IConfigurationManager configurationManager)
    {
        _queryDispatcher = queryDispatcher;
        _configurationManager = configurationManager;
    }

    protected abstract IEnumerable<string> GetExcludedCategoryIds(IConfigurationManager config);

    protected abstract void SaveExcludedCategoryIds(IConfigurationManager config, IEnumerable<string> excludedIds);

    public override async Task OnBindParameterAsync()
    {
        await LoadCategoriesAsync();
    }

    private async Task LoadCategoriesAsync()
    {
        AllCategories.Clear();
        ExcludedCategories.Clear();

        var result = await _queryDispatcher.DispatchAsync(new GetCategoriesQuery());
        var excludedIds = GetExcludedCategoryIds(_configurationManager).ToHashSet();

        var sortedItems = result.Items
            .Select(category => new CategorySelectItem(category.Id, category.Name))
            .OrderBy(x => x.Name)
            .ToList();

        AllCategories.AddRange(sortedItems);

        foreach (var item in AllCategories.Where(c => excludedIds.Contains(c.Id)))
        {
            ExcludedCategories.Add(item);
        }
    }

    [RelayCommand]
    private void Save()
    {
        var excludedIds = ExcludedCategories.Select(c => c.Id);
        SaveExcludedCategoryIds(_configurationManager, excludedIds);

        CloseDialog?.Invoke(new Response(true));
    }

    [RelayCommand]
    private void Cancel()
    {
        CloseWindow?.Invoke();
    }

    public record Response(bool Ok);
}

public record CategorySelectItem(string Id, string Name);
