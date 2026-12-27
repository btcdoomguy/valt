using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Valt.UI.Base;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.UI.Views.Main.Tabs.Transactions;

public partial class FixedExpensesPanelView : ValtBaseUserControl
{
    private FixedExpensesPanelViewModel? _subscribedViewModel;

    public FixedExpensesPanelView()
    {
        InitializeComponent();

        FixedExpenseList.AddHandler(KeyDownEvent, FixedExpenseList_KeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        FixedExpenseList.AddHandler(DoubleTappedEvent, FixedExpenseList_DoubleTapped, RoutingStrategies.Bubble,
            handledEventsToo: true);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedViewModel = null;
        }

        if (DataContext is FixedExpensesPanelViewModel vm)
        {
            _subscribedViewModel = vm;
            _subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;

            if (vm.SelectedFixedExpense is not null)
            {
                ScrollToSelectedFixedExpense();
            }
        }
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedViewModel = null;
        }

        FixedExpenseList.RemoveHandler(KeyDownEvent, FixedExpenseList_KeyDown);
        FixedExpenseList.RemoveHandler(DoubleTappedEvent, FixedExpenseList_DoubleTapped);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FixedExpensesPanelViewModel.SelectedFixedExpense))
            return;

        ScrollToSelectedFixedExpense();
    }

    private void ScrollToSelectedFixedExpense()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (DataContext is FixedExpensesPanelViewModel vm && vm.SelectedFixedExpense is { } item)
            {
                FixedExpenseList.ScrollIntoView(item);
            }
        });
    }

    private void FixedExpenseList_DoubleTapped(object? sender, TappedEventArgs e)
    {
        var vm = DataContext as FixedExpensesPanelViewModel;
        if (vm is null) return;

        var originalSource = e.Source as Control;
        var row = originalSource?.FindAncestorOfType<ListBox>();

        if (row is null || vm.SelectedFixedExpense is null) return;

        _ = vm.OpenFixedExpenseCommand.ExecuteAsync(null);
        e.Handled = true;
    }

    private void FixedExpenseList_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        var vm = DataContext as FixedExpensesPanelViewModel;
        if (vm is null || vm.SelectedFixedExpense is null) return;

        _ = vm.OpenFixedExpenseCommand.ExecuteAsync(null);
        e.Handled = true;
    }

    private void FixedExpenseList_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is FixedExpensesPanelViewModel vm && sender is ListBox listBox)
        {
            vm.SelectedFixedExpense = listBox.SelectedItem as FixedExpensesEntryViewModel;
        }
    }
}
