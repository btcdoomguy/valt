using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Valt.UI.UserControls;
using Valt.UI.Views.Main.Modals.TransactionEditor.ChildViewModels;

namespace Valt.UI.Views.Main.Modals.TransactionEditor.Views;

public partial class CreditTransactionEditorView : UserControl, ITransactionEditorChildView
{
    private BtcInput? _fromBtc;
    private FiatInput? _fromFiat;

    public CreditTransactionEditorView()
    {
        InitializeComponent();

        Loaded += OnLoaded;
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _fromBtc = this.FindControl<BtcInput>("FromBtc");
        _fromFiat = this.FindControl<FiatInput>("FromFiat");
    }

    public void FocusAmountInput()
    {
        if (DataContext is CreditTransactionEditorViewModel { FromAccountIsBtc: true })
        {
            _fromBtc?.Focus();
        }
        else
        {
            _fromFiat?.Focus();
        }
    }
}
