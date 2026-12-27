using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Valt.App.Kernel.Commands;
using Valt.App.Kernel.Queries;
using Valt.App.Modules.Alerts.DTOs;
using Valt.App.Modules.Assets.Commands.DeleteAsset;
using Valt.App.Modules.Assets.Commands.DeleteAssetGroup;
using Valt.App.Modules.Assets.Commands.EditAssetGroup;
using Valt.App.Modules.Assets.Commands.MarkAssetAsSold;
using Valt.App.Modules.Assets.Commands.RefreshLiquidityPool;
using Valt.App.Modules.Assets.Commands.MoveAssetToGroup;
using Valt.App.Modules.Assets.Commands.RepayLoan;
using Valt.App.Modules.Assets.Commands.SetAssetIncludeInNetWorth;
using Valt.App.Modules.Assets.Commands.SetAssetVisibility;
using Valt.App.Modules.Assets.DTOs;
using Valt.App.Modules.Assets.Queries.GetAssetGroups;
using Valt.App.Modules.Assets.Queries.GetAssets;
using Valt.App.Modules.Assets.Queries.GetAssetSummary;
using Valt.Infra.Kernel;
using Valt.Infra.Kernel.BackgroundJobs;
using Valt.Infra.Settings;
using Valt.UI.Base;
using Valt.UI.Lang;
using Valt.UI.Services;
using Valt.UI.State;
using Valt.UI.State.Events;
using Valt.UI.Views;
using Valt.UI.Services.MessageBoxes;
using Valt.Core.Common;
using Valt.Core.Modules.Assets;
using Valt.Core.Modules.Budget.Transactions;
using Valt.UI.Views.Main;
using Valt.UI.Views.Main.Modals.ManageAsset;
using Valt.UI.Views.Main.Modals.ManageAssetGroup;
using Valt.UI.Views.Main.Modals.ManageAssetGroupsList;
using Valt.UI.Views.Main.Modals.TransactionEditor;
using Valt.UI.Views.Main.Modals.UpdateLoanState;
using Valt.UI.Views.Main.Modals.LoanStateHistory;
using Valt.UI.Views.Main.Modals.SoldAssetHistory;
using Valt.UI.Views.Main.Modals.DateSoldPrompt;
using Valt.UI.Views.Main.Tabs.Assets.Models;


namespace Valt.UI.Views.Main.Tabs.Assets;

public partial class AssetsViewModel : ValtTabViewModel, IDisposable
{
    private readonly IQueryDispatcher _queryDispatcher = null!;
    private readonly ICommandDispatcher _commandDispatcher = null!;
    private readonly CurrencySettings _currencySettings = null!;
    private readonly RatesState _ratesState = null!;
    private readonly SecureModeState _secureModeState = null!;
    private readonly IModalFactory _modalFactory = null!;
    private readonly BackgroundJobManager _backgroundJobManager = null!;
    private readonly ILogger<AssetsViewModel> _logger = null!;
    private readonly IFireAndForgetTaskRunner _runner = null!;
    private JobInfo? _assetPriceUpdaterJobInfo;
    private bool _isManualRefreshInProgress;
    private string? _pendingTargetAssetId;

    public event EventHandler<string>? ScrollToAssetRequested;

    [ObservableProperty] private AvaloniaList<AssetViewModel> _assets = new();
    [ObservableProperty] private AvaloniaList<AssetGroupContainerViewModel> _assetGroups = new();
    [ObservableProperty] private AvaloniaList<AssetGroupMenuItem> _availableGroups = new();
    [ObservableProperty] private bool _isLoading = true;
    [ObservableProperty] private bool _isRefreshingPrices;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalValueColor))]
    [NotifyPropertyChangedFor(nameof(TotalSatsColor))]
    [NotifyPropertyChangedFor(nameof(TotalValueFormatted))]
    [NotifyPropertyChangedFor(nameof(TotalAssetsFormatted))]
    [NotifyPropertyChangedFor(nameof(TotalLiabilitiesFormatted))]
    [NotifyPropertyChangedFor(nameof(HasLiabilities))]
    private AssetSummaryDTO? _summary;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectedAssetDetailsVisible))]
    private AssetViewModel? _selectedAsset;

    public bool IsSecureModeEnabled => _secureModeState?.IsEnabled ?? false;

    public bool IsSelectedAssetDetailsVisible => SelectedAsset is not null && !IsSecureModeEnabled;

    public string MainCurrencyCode => _currencySettings?.MainFiatCurrency ?? "USD";

    public string TotalValueColor => Summary?.TotalValueInMainCurrency >= 0 ? "#FFFFFF" : "#F44336";
    public string TotalSatsColor => Summary?.TotalValueInSats >= 0 ? "#FFFFFF" : "#F44336";

    public string TotalValueFormatted => Summary != null
        ? CurrencyDisplay.FormatFiat(Summary.TotalValueInMainCurrency, MainCurrencyCode)
        : "-";

    public string TotalAssetsFormatted => Summary != null
        ? CurrencyDisplay.FormatFiat(Summary.TotalAssetsValueInMainCurrency, MainCurrencyCode)
        : "-";

    public string TotalLiabilitiesFormatted => Summary != null
        ? CurrencyDisplay.FormatFiat(Summary.TotalLiabilitiesInMainCurrency, MainCurrencyCode)
        : "-";

    public bool HasLiabilities => Summary?.LiabilitiesCount > 0;

    /// <summary>
    /// Design-time sample data for XAML previewer.
    /// </summary>
    public static AssetsViewModel DesignTimeSample
    {
        get
        {
            var vm = new AssetsViewModel
            {
                IsLoading = false,
                Summary = new AssetSummaryDTO
                {
                    TotalAssets = 5,
                    VisibleAssets = 5,
                    AssetsIncludedInNetWorth = 4,
                    ValuesByCurrency = new List<AssetValueByCurrencyDTO>
                    {
                        new() { CurrencyCode = "USD", TotalValue = 125432.50m, AssetCount = 3 },
                        new() { CurrencyCode = "BRL", TotalValue = 50000m, AssetCount = 2 }
                    },
                    TotalAssetsValueInMainCurrency = 160432.50m,
                    TotalLiabilitiesInMainCurrency = 25000m,
                    LiabilitiesCount = 1,
                    TotalValueInMainCurrency = 135432.50m,
                    TotalValueInSats = 1_350_000_000
                },
                Assets = new AvaloniaList<AssetViewModel>
                {
                    new(new AssetDTO
                    {
                        Id = "1", Name = "Apple Inc.", AssetTypeId = 0, AssetTypeName = "Stock",
                        Icon = "\xE8F5", IncludeInNetWorth = true, Visible = true,
                        LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 1,
                        CurrentPrice = 185.50m, CurrentValue = 18550m, CurrencyCode = "USD",
                        Quantity = 100, Symbol = "AAPL"
                    }, "USD"),
                    new(new AssetDTO
                    {
                        Id = "2", Name = "Bitcoin ETF", AssetTypeId = 1, AssetTypeName = "ETF",
                        Icon = "\xE8F5", IncludeInNetWorth = true, Visible = true,
                        LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 2,
                        CurrentPrice = 52.30m, CurrentValue = 52300m, CurrencyCode = "USD",
                        Quantity = 1000, Symbol = "IBIT"
                    }, "USD"),
                    new(new AssetDTO
                    {
                        Id = "3", Name = "Beach House", AssetTypeId = 3, AssetTypeName = "Real Estate",
                        Icon = "\xE88A", IncludeInNetWorth = true, Visible = true,
                        LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 3,
                        CurrentPrice = 450000m, CurrentValue = 450000m, CurrencyCode = "USD",
                        Address = "123 Ocean Drive, Miami FL", MonthlyRentalIncome = 3500m
                    }, "USD"),
                    new(new AssetDTO
                    {
                        Id = "4", Name = "BTC Long 5x", AssetTypeId = 5, AssetTypeName = "Leveraged Position",
                        Icon = "\xE8F5", IncludeInNetWorth = true, Visible = true,
                        LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 4,
                        CurrentPrice = 98500m, CurrentValue = 12500m, CurrencyCode = "USD",
                        Collateral = 10000m, EntryPrice = 95000m, Leverage = 5m,
                        LiquidationPrice = 78000m, IsLong = true, PnL = 2500m,
                        PnLPercentage = 25m, DistanceToLiquidation = 20.8m, IsAtRisk = false
                    }, "USD"),
                    new(new AssetDTO
                    {
                        Id = "5", Name = "Gold Bars", AssetTypeId = 4, AssetTypeName = "Commodity",
                        Icon = "\xE8F5", IncludeInNetWorth = false, Visible = true,
                        LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 5,
                        CurrentPrice = 2050m, CurrentValue = 10250m, CurrencyCode = "USD",
                        Quantity = 5, Symbol = "XAU"
                    }, "USD")
                },
                AssetGroups = new AvaloniaList<AssetGroupContainerViewModel>
                {
                    new AssetGroupContainerViewModel(null, null, null)
                    {
                        Assets = new AvaloniaList<AssetViewModel>
                        {
                            new(new AssetDTO
                            {
                                Id = "1", Name = "Apple Inc.", AssetTypeId = 0, AssetTypeName = "Stock",
                                Icon = "\xE8F5", IncludeInNetWorth = true, Visible = true,
                                LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 1,
                                CurrentPrice = 185.50m, CurrentValue = 18550m, CurrencyCode = "USD",
                                Quantity = 100, Symbol = "AAPL"
                            }, "USD"),
                            new(new AssetDTO
                            {
                                Id = "2", Name = "Bitcoin ETF", AssetTypeId = 1, AssetTypeName = "ETF",
                                Icon = "\xE8F5", IncludeInNetWorth = true, Visible = true,
                                LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 2,
                                CurrentPrice = 52.30m, CurrentValue = 52300m, CurrencyCode = "USD",
                                Quantity = 1000, Symbol = "IBIT"
                            }, "USD")
                        }
                    },
                    new AssetGroupContainerViewModel("group-1", "Investments", "Long-term holdings")
                    {
                        Assets = new AvaloniaList<AssetViewModel>
                        {
                            new(new AssetDTO
                            {
                                Id = "3", Name = "Beach House", AssetTypeId = 3, AssetTypeName = "Real Estate",
                                Icon = "\xE88A", IncludeInNetWorth = true, Visible = true,
                                LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 3,
                                CurrentPrice = 450000m, CurrentValue = 450000m, CurrencyCode = "USD",
                                Address = "123 Ocean Drive, Miami FL", MonthlyRentalIncome = 3500m
                            }, "USD"),
                            new(new AssetDTO
                            {
                                Id = "4", Name = "BTC Long 5x", AssetTypeId = 5, AssetTypeName = "Leveraged Position",
                                Icon = "\xE8F5", IncludeInNetWorth = true, Visible = true,
                                LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 4,
                                CurrentPrice = 98500m, CurrentValue = 12500m, CurrencyCode = "USD",
                                Collateral = 10000m, EntryPrice = 95000m, Leverage = 5m,
                                LiquidationPrice = 78000m, IsLong = true, PnL = 2500m,
                                PnLPercentage = 25m, DistanceToLiquidation = 20.8m, IsAtRisk = false
                            }, "USD")
                        }
                    },
                    new AssetGroupContainerViewModel(null, null, null)
                    {
                        Assets = new AvaloniaList<AssetViewModel>
                        {
                            new(new AssetDTO
                            {
                                Id = "5", Name = "Gold Bars", AssetTypeId = 4, AssetTypeName = "Commodity",
                                Icon = "\xE8F5", IncludeInNetWorth = false, Visible = true,
                                LastPriceUpdateAt = DateTime.Now, CreatedAt = DateTime.Now, DisplayOrder = 5,
                                CurrentPrice = 2050m, CurrentValue = 10250m, CurrencyCode = "USD",
                                Quantity = 5, Symbol = "XAU"
                            }, "USD")
                        }
                    }
                }
            };
            return vm;
        }
    }

    /// <summary>
    /// Private constructor for design-time use only.
    /// </summary>
    private AssetsViewModel() { }

    public AssetsViewModel(
        IQueryDispatcher queryDispatcher,
        ICommandDispatcher commandDispatcher,
        CurrencySettings currencySettings,
        RatesState ratesState,
        SecureModeState secureModeState,
        IModalFactory modalFactory,
        BackgroundJobManager backgroundJobManager,
        IFireAndForgetTaskRunner runner,
        ILogger<AssetsViewModel> logger)
    {
        _queryDispatcher = queryDispatcher;
        _commandDispatcher = commandDispatcher;
        _currencySettings = currencySettings;
        _ratesState = ratesState;
        _secureModeState = secureModeState;
        _modalFactory = modalFactory;
        _backgroundJobManager = backgroundJobManager;
        _runner = runner;
        _logger = logger;

        _secureModeState.PropertyChanged += OnSecureModeStatePropertyChanged;
        _ratesState.PropertyChanged += OnRatesStatePropertyChanged;

        // Subscribe to asset price updater job state changes
        _assetPriceUpdaterJobInfo = _backgroundJobManager.GetJobInfos()
            .FirstOrDefault(j => j.Job.SystemName == BackgroundJobSystemNames.AssetPriceUpdater);
        if (_assetPriceUpdaterJobInfo != null)
        {
            _assetPriceUpdaterJobInfo.PropertyChanged += OnAssetPriceUpdaterJobPropertyChanged;
            IsRefreshingPrices = _assetPriceUpdaterJobInfo.State == BackgroundJobState.Running;
        }

        WeakReferenceMessenger.Default.Register<SettingsChangedMessage>(this, (recipient, message) =>
        {
            if (message.PropertyName == nameof(CurrencySettings.MainFiatCurrency))
            {
                OnPropertyChanged(nameof(MainCurrencyCode));
                LoadAssetsAsync(showLoadingIndicator: false).FireAndForgetSafeAsync(_runner, _logger);
            }
        });

        WeakReferenceMessenger.Default.Register<AddAssetRequested>(this, OnAddAssetRequested);

        WeakReferenceMessenger.Default.Register<LoanStateUpdatedMessage>(this, (recipient, message) =>
        {
            LoadAssetsAsync(showLoadingIndicator: false).FireAndForgetSafeAsync(_runner, _logger);
        });

        WeakReferenceMessenger.Default.Register<NavigateToAlertTargetMessage>(this, OnNavigateToAlertTarget);
    }

    private void OnNavigateToAlertTarget(object recipient, NavigateToAlertTargetMessage message)
    {
        if (message.Category is not (AlertCategory.BtcLoan or AlertCategory.LeveragedPosition or AlertCategory.LiquidityPool))
            return;

        if (!TrySelectAssetById(message.TargetEntityId) && (Assets.Count == 0 || IsLoading))
        {
            _pendingTargetAssetId = message.TargetEntityId;
        }
    }

    private bool TrySelectAssetById(string assetId)
    {
        var target = Assets.FirstOrDefault(a => a.Id == assetId);
        if (target is null)
            return false;

        if (SelectedAsset is not null && SelectedAsset != target)
        {
            SelectedAsset.IsSelected = false;
        }

        target.IsSelected = true;
        SelectedAsset = target;
        ScrollToAssetRequested?.Invoke(this, target.Id);
        return true;
    }

    private void OnAddAssetRequested(object recipient, AddAssetRequested message)
    {
        AddAssetCommand.Execute(null);
    }

    public void Initialize()
    {
        LoadAssetsAsync().FireAndForgetSafeAsync(_runner, _logger);
    }

    public override MainViewTabNames TabName => MainViewTabNames.AssetsPageContent;

    public override async Task RefreshAsync()
    {
        await LoadAssetsAsync(showLoadingIndicator: AssetGroups.Count == 0 && Assets.Count == 0);
    }

    private async Task LoadAssetsAsync(bool showLoadingIndicator = true)
    {
        try
        {
            if (showLoadingIndicator)
                IsLoading = true;

            var assets = await _queryDispatcher.DispatchAsync(new GetAssetsQuery());
            var groups = await _queryDispatcher.DispatchAsync(new GetAssetGroupsQuery());

            var viewModels = assets
                .Select(a => new AssetViewModel(a, _currencySettings.MainFiatCurrency))
                .ToList();

            var groupContainers = new List<AssetGroupContainerViewModel>();
            foreach (var group in groups.OrderBy(g => g.DisplayOrder))
            {
                var groupAssets = viewModels
                    .Where(a => a.GroupId == group.Id)
                    .OrderBy(a => a.AssetType)
                    .ThenBy(a => a.Name)
                    .ToList();

                if (groupAssets.Count > 0)
                {
                    var container = new AssetGroupContainerViewModel(group.Id, group.Name, group.Description);
                    container.Assets.AddRange(groupAssets);
                    groupContainers.Add(container);
                }
            }

            var ungrouped = viewModels
                .Where(a => string.IsNullOrEmpty(a.GroupId))
                .OrderBy(a => a.AssetType)
                .ThenBy(a => a.Name)
                .ToList();

            if (ungrouped.Count > 0)
            {
                var ungroupedContainer = new AssetGroupContainerViewModel(null, null, null);
                ungroupedContainer.Assets.AddRange(ungrouped);
                groupContainers.Add(ungroupedContainer);
            }

            var availableGroups = groups
                .OrderBy(g => g.Name)
                .Select(g => new AssetGroupMenuItem(g.Id, g.Name))
                .ToList();

            // Load summary before updating UI collections so cards and summary update together
            var btcPriceUsd = _ratesState.BitcoinPrice;
            var fiatRates = _ratesState.FiatRates;

            var summary = await _queryDispatcher.DispatchAsync(new GetAssetSummaryQuery
            {
                MainCurrencyCode = _currencySettings.MainFiatCurrency,
                BtcPriceUsd = btcPriceUsd,
                FiatRates = fiatRates
            });

            // Save current selection before updating
            var currentSelectedAssetId = SelectedAsset?.Id;

            void ApplyLoadedAssets()
            {
                Assets.Clear();
                Assets.AddRange(viewModels);

                AssetGroups.Clear();
                AssetGroups.AddRange(groupContainers);

                AvailableGroups.Clear();
                AvailableGroups.AddRange(availableGroups);

                if (!string.IsNullOrEmpty(_pendingTargetAssetId))
                {
                    var pendingId = _pendingTargetAssetId;
                    _pendingTargetAssetId = null;
                    TrySelectAssetById(pendingId);
                }
                else if (!string.IsNullOrEmpty(currentSelectedAssetId))
                {
                    if (!TrySelectAssetById(currentSelectedAssetId))
                    {
                        SelectedAsset = null;
                    }
                }

                Summary = summary;
            }

            if (Application.Current is null || Dispatcher.UIThread.CheckAccess())
            {
                ApplyLoadedAssets();
            }
            else
            {
                await Dispatcher.UIThread.InvokeAsync(ApplyLoadedAssets);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading assets");
        }
        finally
        {
            if (showLoadingIndicator)
                IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task AddAsset()
    {
        if (IsSecureModeEnabled) return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var modal = (ManageAssetView)await _modalFactory.CreateAsync(
            ApplicationModalNames.ManageAsset,
            ownerWindow);

        var result = await modal.ShowDialogSafeAsync<ManageAssetViewModel.Response?>(ownerWindow);

        if (result?.Ok == true)
        {
            await LoadAssetsAsync();
            NotifyAssetSummaryUpdated();
        }
    }

    [RelayCommand]
    private async Task EditAsset(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled) return;
        if (asset is null)
            return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var modal = (ManageAssetView)await _modalFactory.CreateAsync(
            ApplicationModalNames.ManageAsset,
            ownerWindow,
            asset.Id);

        var result = await modal.ShowDialogSafeAsync<ManageAssetViewModel.Response?>(ownerWindow);

        if (result?.Ok == true)
        {
            await LoadAssetsAsync();
            NotifyAssetSummaryUpdated();
        }
    }

    [RelayCommand]
    private async Task DeleteAsset(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled) return;
        if (asset is null)
            return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var confirmed = await MessageBoxHelper.ShowQuestionAsync(
            language.Assets_Delete_Alert,
            language.Assets_Delete_Message,
            ownerWindow);

        if (!confirmed)
            return;

        var result = await _commandDispatcher.DispatchAsync(new DeleteAssetCommand
        {
            AssetId = asset.Id
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            return;
        }

        await LoadAssetsAsync();
        NotifyAssetSummaryUpdated();
    }

    [RelayCommand]
    private async Task MarkAssetAsSold(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled || asset is null) return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var confirmed = await MessageBoxHelper.ShowQuestionAsync(
            language.SoldAssetHistory_MarkAsSoldConfirmation_Title,
            language.SoldAssetHistory_MarkAsSoldConfirmation_Message,
            ownerWindow);

        if (!confirmed)
            return;

        var modal = (DateSoldPromptView)await _modalFactory.CreateAsync(
            ApplicationModalNames.DateSoldPrompt,
            ownerWindow);

        var response = await modal.ShowDialogSafeAsync<DateSoldPromptViewModel.Response?>(ownerWindow);
        if (response is null || response.DateSold is null)
            return;

        var result = await _commandDispatcher.DispatchAsync(new MarkAssetAsSoldCommand
        {
            AssetId = asset.Id,
            DateSold = DateOnly.FromDateTime(response.DateSold.Value)
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            return;
        }

        var recordProceeds = await MessageBoxHelper.ShowQuestionAsync(
            language.SoldAssetHistory_RecordProceeds_Title,
            language.SoldAssetHistory_RecordProceeds_Message,
            ownerWindow);

        if (recordProceeds)
        {
            var request = new TransactionEditorViewModel.Request
            {
                Date = DateTime.Now,
                Name = GenerateSellTransactionName(asset),
                DefaultFromFiatValue = FiatValue.New(Math.Abs(asset.CurrentValue)),
                Notes = GenerateSellTransactionNotes(asset),
                DefaultMode = asset.CurrentValue >= 0 ? TransactionTypes.Credit : TransactionTypes.Debt
            };

            var editor = (TransactionEditorView)await _modalFactory.CreateAsync(
                ApplicationModalNames.TransactionEditor,
                ownerWindow,
                request);

            await editor.ShowDialogSafeAsync<TransactionEditorViewModel.Response?>(ownerWindow);
        }

        await LoadAssetsAsync();
        NotifyAssetSummaryUpdated();
    }

    private static string GenerateSellTransactionName(AssetViewModel asset)
    {
        var pnl = asset.PnL ?? asset.CurrentValue;
        return pnl >= 0
            ? string.Format(language.Assets_Sell_TransactionName_Profit, asset.Name)
            : string.Format(language.Assets_Sell_TransactionName_Loss, asset.Name);
    }

    private static string GenerateSellTransactionNotes(AssetViewModel asset)
    {
        return asset.AssetType switch
        {
            AssetTypes.LeveragedPosition => GenerateLeveragedPositionNotes(asset),
            AssetTypes.RealEstate => GenerateRealEstateNotes(asset),
            AssetTypes.LiquidityPool => $"{asset.PoolPairFormatted} ({asset.PoolNetworkProtocolFormatted})",
            _ => GenerateBasicAssetNotes(asset)
        };
    }

    private static string GenerateLeveragedPositionNotes(AssetViewModel asset)
    {
        var resultType = (asset.PnL ?? 0) >= 0
            ? language.Assets_Sell_Profit
            : language.Assets_Sell_Loss;
        return string.Format(language.Assets_Sell_Notes_Leveraged,
            resultType, asset.EntryPriceFormatted, asset.LeverageFormatted);
    }

    private static string GenerateRealEstateNotes(AssetViewModel asset)
    {
        var address = !string.IsNullOrEmpty(asset.Address) ? asset.Address : asset.Name;
        return string.Format(language.Assets_Sell_Notes_RealEstate,
            address, asset.AcquisitionPriceFormatted);
    }

    private static string GenerateBasicAssetNotes(AssetViewModel asset)
    {
        var identifier = !string.IsNullOrEmpty(asset.Symbol) ? asset.Symbol : asset.Name;
        return string.Format(language.Assets_Sell_Notes_Basic,
            identifier, asset.AcquisitionPriceFormatted);
    }

    [RelayCommand]
    private async Task RefreshLiquidityPool(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled || asset is null || !asset.IsLiquidityPool)
            return;

        var result = await _commandDispatcher.DispatchAsync(new RefreshLiquidityPoolCommand
        {
            AssetId = asset.Id
        });

        if (result.IsFailure)
        {
            var ownerWindow = GetUserControlOwnerWindow?.Invoke();
            if (ownerWindow is not null)
                await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            return;
        }

        await LoadAssetsAsync();
        NotifyAssetSummaryUpdated();
    }

    [RelayCommand]
    private async Task UpdateLoanState(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled) return;
        if (asset is null || !asset.IsBtcLoan)
            return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var modal = (UpdateLoanStateView)await _modalFactory.CreateAsync(
            ApplicationModalNames.UpdateLoanState,
            ownerWindow,
            new UpdateLoanStateViewModel.Request { AssetId = asset.Id });

        var result = await modal.ShowDialogSafeAsync<UpdateLoanStateViewModel.Response?>(ownerWindow);

        if (result?.Ok == true)
        {
            await LoadAssetsAsync();
            WeakReferenceMessenger.Default.Send(new LoanStateUpdatedMessage());
            NotifyAssetSummaryUpdated();
        }
    }

    [RelayCommand]
    private async Task OpenLoanStateHistory(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled) return;
        if (asset is null || !asset.IsBtcLoan)
            return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var modal = (LoanStateHistoryView)await _modalFactory.CreateAsync(
            ApplicationModalNames.LoanStateHistory,
            ownerWindow,
            new LoanStateHistoryViewModel.Request { AssetId = asset.Id });

        await modal.ShowDialogSafeAsync<LoanStateHistoryViewModel.Response?>(ownerWindow);
    }

    [RelayCommand]
    private async Task OpenHistory()
    {
        if (IsSecureModeEnabled) return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var modal = (SoldAssetHistoryView)await _modalFactory.CreateAsync(
            ApplicationModalNames.SoldAssetHistory,
            ownerWindow);

        var result = await modal.ShowDialogSafeAsync<SoldAssetHistoryViewModel.Response?>(ownerWindow);

        if (result?.WasRestored == true)
        {
            await LoadAssetsAsync();
            NotifyAssetSummaryUpdated();
        }
    }

    [RelayCommand]
    private async Task RepayLoan(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled) return;
        if (asset is null || !asset.IsLoanOrLending)
            return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var confirmed = await MessageBoxHelper.ShowQuestionAsync(
            language.Assets_RepayLoan_Alert,
            language.Assets_RepayLoan_Message,
            ownerWindow);

        if (!confirmed)
            return;

        var result = await _commandDispatcher.DispatchAsync(new RepayLoanCommand
        {
            AssetId = asset.Id
        });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            return;
        }

        await LoadAssetsAsync();
        NotifyAssetSummaryUpdated();
    }

    [RelayCommand]
    private async Task ToggleVisibility(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled) return;
        if (asset is null)
            return;

        var result = await _commandDispatcher.DispatchAsync(new SetAssetVisibilityCommand
        {
            AssetId = asset.Id,
            Visible = !asset.Visible
        });

        if (result.IsFailure)
        {
            var ownerWindow = GetUserControlOwnerWindow?.Invoke();
            if (ownerWindow is not null)
            {
                await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            }
            return;
        }

        await LoadAssetsAsync();
        NotifyAssetSummaryUpdated();
    }

    [RelayCommand]
    private async Task ToggleIncludeInNetWorth(AssetViewModel? asset)
    {
        if (IsSecureModeEnabled) return;
        if (asset is null)
            return;

        var result = await _commandDispatcher.DispatchAsync(new SetAssetIncludeInNetWorthCommand
        {
            AssetId = asset.Id,
            IncludeInNetWorth = !asset.IncludeInNetWorth
        });

        if (result.IsFailure)
        {
            var ownerWindow = GetUserControlOwnerWindow?.Invoke();
            if (ownerWindow is not null)
            {
                await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            }
            return;
        }

        await LoadAssetsAsync();
        NotifyAssetSummaryUpdated();
    }

    [RelayCommand(CanExecute = nameof(CanRefreshPrices))]
    private async Task RefreshPrices()
    {
        try
        {
            _isManualRefreshInProgress = true;
            IsRefreshingPrices = true;
            await _backgroundJobManager.TriggerJobAndWaitAsync(BackgroundJobSystemNames.AssetPriceUpdater);
            await LoadAssetsAsync(showLoadingIndicator: false);
            NotifyAssetSummaryUpdated();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error refreshing asset prices");
        }
        finally
        {
            _isManualRefreshInProgress = false;
            IsRefreshingPrices = false;
        }
    }

    private bool CanRefreshPrices() => !IsRefreshingPrices;

    partial void OnIsRefreshingPricesChanged(bool value)
    {
        RefreshPricesCommand.NotifyCanExecuteChanged();
    }

    #region Asset Group Management

    [RelayCommand]
    private async Task AddAssetGroup()
    {
        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var window =
            (ManageAssetGroupsListView)await _modalFactory!.CreateAsync(ApplicationModalNames.ManageAssetGroupsList, ownerWindow)!;

        _ = await window.ShowDialogSafeAsync<ManageAssetGroupsListViewModel.Response?>(ownerWindow);

        await LoadAssetsAsync();
    }

    [RelayCommand]
    private async Task EditAssetGroup(AssetGroupContainerViewModel group)
    {
        if (group.Id is null) return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var window =
            (ManageAssetGroupView)await _modalFactory!.CreateAsync(ApplicationModalNames.ManageAssetGroup, ownerWindow, group.Id)!;

        var result = await window.ShowDialogSafeAsync<ManageAssetGroupViewModel.Response?>(ownerWindow);

        if (result is null)
            return;

        await LoadAssetsAsync();
    }

    [RelayCommand]
    private async Task DeleteAssetGroup(AssetGroupContainerViewModel group)
    {
        if (group.Id is null) return;

        var ownerWindow = GetUserControlOwnerWindow?.Invoke();
        if (ownerWindow is null)
            return;

        var confirmed = await MessageBoxHelper.ShowQuestionAsync(
            language.Assets_DeleteGroup,
            language.Assets_DeleteGroupConfirmation,
            ownerWindow);

        if (!confirmed)
            return;

        var result = await _commandDispatcher.DispatchAsync(new DeleteAssetGroupCommand { GroupId = group.Id });

        if (result.IsFailure)
        {
            await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            return;
        }

        await LoadAssetsAsync();
    }

    /// <summary>
    /// Stores the asset for which the context menu was opened.
    /// </summary>
    private AssetViewModel? _contextMenuAsset;

    [RelayCommand]
    private void SetContextMenuAsset(AssetViewModel? asset)
    {
        _contextMenuAsset = asset;
    }

    [RelayCommand]
    private async Task MoveAssetToGroup(AssetGroupMenuItem? group)
    {
        if (group is null || _contextMenuAsset is null) return;

        var result = await _commandDispatcher.DispatchAsync(
            new MoveAssetToGroupCommand
            {
                AssetId = _contextMenuAsset.Id,
                TargetGroupId = group.Id
            });

        if (result.IsFailure)
        {
            var ownerWindow = GetUserControlOwnerWindow?.Invoke();
            if (ownerWindow is not null)
            {
                await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            }
            return;
        }

        await LoadAssetsAsync();
        NotifyAssetSummaryUpdated();
    }

    [RelayCommand]
    private async Task RemoveAssetFromGroup(AssetViewModel? asset)
    {
        if (asset is null) return;

        var result = await _commandDispatcher.DispatchAsync(
            new MoveAssetToGroupCommand
            {
                AssetId = asset.Id,
                TargetGroupId = null
            });

        if (result.IsFailure)
        {
            var ownerWindow = GetUserControlOwnerWindow?.Invoke();
            if (ownerWindow is not null)
            {
                await MessageBoxHelper.ShowErrorAsync(language.Error, result.Error!.Message, ownerWindow);
            }
            return;
        }

        await LoadAssetsAsync();
        NotifyAssetSummaryUpdated();
    }

    #endregion

    private void NotifyAssetSummaryUpdated()
    {
        WeakReferenceMessenger.Default.Send(new AssetSummaryUpdatedMessage());
    }

    private void OnSecureModeStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsSecureModeEnabled));
        OnPropertyChanged(nameof(IsSelectedAssetDetailsVisible));
    }

    private void OnRatesStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not nameof(RatesState.FiatRates))
            return;

        // Refresh summary when rates change without flashing the loading overlay
        LoadAssetsAsync(showLoadingIndicator: false).FireAndForgetSafeAsync(_runner, _logger);
    }

    private void OnAssetPriceUpdaterJobPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(JobInfo.State) && _assetPriceUpdaterJobInfo != null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_isManualRefreshInProgress)
                    return;

                IsRefreshingPrices = _assetPriceUpdaterJobInfo.State == BackgroundJobState.Running;
            });
        }
    }

    public void Dispose()
    {
        _secureModeState.PropertyChanged -= OnSecureModeStatePropertyChanged;
        _ratesState.PropertyChanged -= OnRatesStatePropertyChanged;
        if (_assetPriceUpdaterJobInfo != null)
            _assetPriceUpdaterJobInfo.PropertyChanged -= OnAssetPriceUpdaterJobPropertyChanged;
        WeakReferenceMessenger.Default.Unregister<SettingsChangedMessage>(this);
        WeakReferenceMessenger.Default.Unregister<AddAssetRequested>(this);
        WeakReferenceMessenger.Default.Unregister<LoanStateUpdatedMessage>(this);
        WeakReferenceMessenger.Default.Unregister<NavigateToAlertTargetMessage>(this);
    }
}
