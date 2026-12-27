using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Valt.UI.Base;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.UI.Views.Main.Tabs.Transactions;

public partial class GoalsPanelView : ValtBaseUserControl
{
    private GoalsPanelViewModel? _subscribedViewModel;

    public GoalsPanelView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedViewModel = null;
        }

        if (DataContext is GoalsPanelViewModel vm)
        {
            _subscribedViewModel = vm;
            _subscribedViewModel.PropertyChanged += OnViewModelPropertyChanged;

            if (vm.SelectedGoal is not null)
            {
                ScrollToSelectedGoal();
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
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(GoalsPanelViewModel.SelectedGoal))
            return;

        ScrollToSelectedGoal();
    }

    private void ScrollToSelectedGoal()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (DataContext is GoalsPanelViewModel vm && vm.SelectedGoal is { } item)
            {
                GoalsList.ScrollIntoView(item);
            }
        });
    }

    private void GoalsList_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is GoalsPanelViewModel vm && sender is ListBox listBox)
        {
            vm.SelectedGoal = listBox.SelectedItem as GoalEntryViewModel;
        }
    }
}
