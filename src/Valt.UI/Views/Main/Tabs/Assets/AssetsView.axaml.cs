using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Valt.UI.Base;
using Valt.UI.Views.Main.Tabs.Assets.Models;

namespace Valt.UI.Views.Main.Tabs.Assets;

public partial class AssetsView : ValtBaseUserControl
{
    private AssetsViewModel? _subscribedViewModel;

    public AssetsView()
    {
        InitializeComponent();

        AssetsItemsControl.AddHandler(KeyDownEvent, AssetsItemsControl_KeyDownHandler, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (DataContext is AssetsViewModel vm)
        {
            if (_subscribedViewModel != vm)
            {
                if (_subscribedViewModel is not null)
                    _subscribedViewModel.ScrollToAssetRequested -= OnScrollToAssetRequested;
                _subscribedViewModel = vm;
                _subscribedViewModel.ScrollToAssetRequested += OnScrollToAssetRequested;
            }
            vm.Initialize();

            if (vm.SelectedAsset is not null)
            {
                OnScrollToAssetRequested(vm, vm.SelectedAsset.Id);
            }
        }
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.ScrollToAssetRequested -= OnScrollToAssetRequested;
            _subscribedViewModel = null;
        }

        AssetsItemsControl.RemoveHandler(KeyDownEvent, AssetsItemsControl_KeyDownHandler);
    }

    private void OnScrollToAssetRequested(object? sender, string assetId)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var card = AssetsItemsControl
                .GetVisualDescendants()
                .OfType<Border>()
                .FirstOrDefault(b => b.DataContext is AssetViewModel a && a.Id == assetId);
            card?.BringIntoView();
        });
    }

    private void AssetsItemsControl_KeyDownHandler(object? sender, KeyEventArgs e)
    {
        var vm = DataContext as AssetsViewModel;
        if (vm is null) return;
        if (vm.IsSecureModeEnabled) return;

        // F2 to add new asset
        if (e.Key == Key.F2)
        {
            _ = vm.AddAssetCommand.ExecuteAsync(null);
            e.Handled = true;
            return;
        }

        // Enter to edit selected asset
        if (e.Key == Key.Enter && vm.SelectedAsset is not null)
        {
            _ = vm.EditAssetCommand.ExecuteAsync(vm.SelectedAsset);
            e.Handled = true;
        }
    }

    private void AssetCard_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Border { DataContext: AssetViewModel assetVm })
            return;

        var vm = DataContext as AssetsViewModel;
        if (vm is null) return;

        // Clear previous selection
        if (vm.SelectedAsset is not null && vm.SelectedAsset != assetVm)
        {
            vm.SelectedAsset.IsSelected = false;
        }

        // Set new selection
        assetVm.IsSelected = true;
        vm.SelectedAsset = assetVm;

        // Handle double-click for edit (left button only)
        if (vm.IsSecureModeEnabled) return;

        var point = e.GetCurrentPoint((Visual?)sender);
        if (point.Properties.IsLeftButtonPressed && e.ClickCount == 2)
        {
            _ = vm.EditAssetCommand.ExecuteAsync(assetVm);
            e.Handled = true;
        }
    }

    private void AssetCard_ContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        var vm = DataContext as AssetsViewModel;
        if (vm?.IsSecureModeEnabled == true)
        {
            e.Handled = true;
        }
    }

    private void MoveToGroupMenu_OnSubmenuOpened(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem) return;
        if (menuItem.DataContext is not AssetViewModel asset) return;
        if (DataContext is not AssetsViewModel vm) return;

        vm.SetContextMenuAssetCommand.Execute(asset);
    }
}
