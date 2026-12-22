using System;
using System.Linq;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Valt.UI.Base;
using Valt.UI.Views.Main.Modals.TransactionEditor.Views;

namespace Valt.UI.Views.Main.Modals.TransactionEditor;

public partial class TransactionEditorView : ValtBaseWindow
{
    public TransactionEditorView()
    {
        InitializeComponent();

        Loaded += OnLoaded;
        this.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not TransactionEditorViewModel viewModel) return;

        AutoCompleteTransactionNameBox.AsyncPopulator = viewModel.GetTransactionTermsAsync;
        AutoCompleteTransactionNameBox.DropDownClosed -= AutoCompleteTransactionNameBox_OnDropDownClosed;
        AutoCompleteTransactionNameBox.DropDownClosed += AutoCompleteTransactionNameBox_OnDropDownClosed;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        var viewModel = DataContext as TransactionEditorViewModel;
        if (viewModel is null) return;

        Dispatcher.UIThread.Post(() =>
        {
            if (viewModel.TransactionFixedExpenseReference is not null || viewModel.IsCopyTransaction)
            {
                var childView = ChildContentControl?.GetVisualDescendants().OfType<ITransactionEditorChildView>().FirstOrDefault();
                childView?.FocusAmountInput();
            }
            else
            {
                AutoCompleteTransactionNameBox.Focus();
            }
        }, DispatcherPriority.ApplicationIdle);
    }

    private void AutoCompleteTransactionNameBox_OnDropDownClosed(object? sender, EventArgs e)
    {
        if (DataContext is not TransactionEditorViewModel viewModel) return;
        if (viewModel.TransactionTermResult is null) return;
        if (viewModel.TransactionTermResult.Name != viewModel.Name) return;
        if (viewModel.ActiveChildViewModel is not { FromAccount: not null }) return;

        Dispatcher.UIThread.Post(() =>
        {
            var childView = ChildContentControl?.GetVisualDescendants().OfType<ITransactionEditorChildView>().FirstOrDefault();
            childView?.FocusAmountInput();
        }, DispatcherPriority.ApplicationIdle);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not TransactionEditorViewModel viewModel) return;
        if (e.KeyModifiers == KeyModifiers.Control)
        {
            switch (e.Key)
            {
                case Key.D1:
                    viewModel.SwitchToDebtCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D2:
                    viewModel.SwitchToCreditCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.D3:
                    viewModel.SwitchToTransferCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.Left:
                    viewModel.PreviousDayCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.Right:
                    viewModel.NextDayCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.R:
                    viewModel.SelectTodayCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.Enter:
                    viewModel.ProcessEnterCommand.Execute(null);
                    e.Handled = true;
                    break;
            }
        }
        else if (e.Key == Key.Enter)
        {
            viewModel.ProcessEnterCommand.Execute(null);
        }
    }
}
