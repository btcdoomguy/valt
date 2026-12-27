using Valt.App.Modules.Alerts.DTOs;

namespace Valt.UI.Views.Main;

public record AddTransactionRequested();
public record AddAvgPriceLineRequested();
public record AddAssetRequested();
public record NavigateToAlertTargetMessage(AlertCategory Category, string TargetEntityId);