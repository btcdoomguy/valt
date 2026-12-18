using Valt.Core.Common;
using Valt.Core.Kernel;
using Valt.Core.Modules.Assets.Details;
using Valt.Core.Modules.Assets.Events;

namespace Valt.Core.Modules.Assets;

public sealed class Asset : AggregateRoot<AssetId>
{
    public AssetName Name { get; private set; }
    public IAssetDetails Details { get; private set; }
    public Icon Icon { get; private set; }
    public bool IncludeInNetWorth { get; private set; }
    public bool Visible { get; private set; }
    public bool IsSold { get; private set; }
    public DateOnly? DateSold { get; private set; }
    public bool PreviousVisibility { get; private set; }
    public DateTime LastPriceUpdateAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public int DisplayOrder { get; private set; }
    public AssetGroupId? GroupId { get; private set; }

    private Asset(
        AssetId id,
        AssetName name,
        IAssetDetails details,
        Icon icon,
        bool includeInNetWorth,
        bool visible,
        DateTime lastPriceUpdateAt,
        DateTime createdAt,
        int displayOrder,
        AssetGroupId? groupId,
        int version,
        bool isSold,
        DateOnly? dateSold,
        bool previousVisibility)
    {
        Id = id;
        Name = name;
        Details = details;
        Icon = icon;
        IncludeInNetWorth = includeInNetWorth;
        Visible = visible;
        IsSold = isSold;
        DateSold = dateSold;
        PreviousVisibility = previousVisibility;
        LastPriceUpdateAt = lastPriceUpdateAt;
        CreatedAt = createdAt;
        DisplayOrder = displayOrder;
        GroupId = groupId;
        Version = version;
    }

    public static Asset Create(
        AssetId id,
        AssetName name,
        IAssetDetails details,
        Icon icon,
        bool includeInNetWorth,
        bool visible,
        DateTime lastPriceUpdateAt,
        DateTime createdAt,
        int displayOrder,
        AssetGroupId? groupId,
        int version,
        bool isSold,
        DateOnly? dateSold,
        bool previousVisibility)
    {
        return new Asset(id, name, details, icon, includeInNetWorth, visible, lastPriceUpdateAt, createdAt, displayOrder, groupId, version, isSold, dateSold, previousVisibility);
    }

    public static Asset New(
        AssetName name,
        IAssetDetails details,
        Icon icon,
        bool includeInNetWorth = true,
        bool visible = true,
        int displayOrder = 0,
        AssetGroupId? groupId = null)
    {
        var now = DateTime.UtcNow;
        var asset = new Asset(
            new AssetId(),
            name,
            details,
            icon,
            includeInNetWorth,
            visible,
            now,
            now,
            displayOrder,
            groupId,
            0,
            isSold: false,
            dateSold: null,
            previousVisibility: true);

        asset.AddEvent(new AssetCreatedEvent(asset));
        return asset;
    }

    public void Edit(
        AssetName name,
        IAssetDetails details,
        Icon icon,
        bool includeInNetWorth,
        bool visible)
    {
        Name = name;
        Details = details;
        Icon = icon;
        IncludeInNetWorth = includeInNetWorth;
        Visible = visible;

        AddEvent(new AssetUpdatedEvent(this));
    }

    public void UpdatePrice(decimal newPrice)
    {
        var oldPrice = GetCurrentPrice();
        if (oldPrice == newPrice)
            return;

        Details = Details.WithUpdatedPrice(newPrice);
        LastPriceUpdateAt = DateTime.UtcNow;

        AddEvent(new AssetPriceUpdatedEvent(this, oldPrice, newPrice));
    }

    public void UpdateLiquidityPoolState(LiquidityPoolDetails updatedDetails)
    {
        if (Details is not LiquidityPoolDetails)
            throw new InvalidOperationException("UpdateLiquidityPoolState can only be called on LiquidityPool assets");

        var oldValue = GetCurrentValue();
        Details = updatedDetails;
        LastPriceUpdateAt = DateTime.UtcNow;

        var newValue = GetCurrentValue();
        if (oldValue != newValue)
        {
            AddEvent(new AssetPriceUpdatedEvent(this, oldValue, newValue));
        }
    }

    public void SetDisplayOrder(int order)
    {
        DisplayOrder = order;
        AddEvent(new AssetUpdatedEvent(this));
    }

    public void SetVisibility(bool visible)
    {
        Visible = visible;
        AddEvent(new AssetUpdatedEvent(this));
    }

    public void SetIncludeInNetWorth(bool include)
    {
        IncludeInNetWorth = include;
        AddEvent(new AssetUpdatedEvent(this));
    }

    public void AssignToGroup(AssetGroupId? groupId)
    {
        if (GroupId == groupId)
            return;

        GroupId = groupId;
        AddEvent(new AssetUpdatedEvent(this));
    }

    public void MarkAsSold(DateOnly? dateSold)
    {
        if (IsSold)
            return;

        IsSold = true;
        DateSold = dateSold ?? DateOnly.FromDateTime(DateTime.Today);
        PreviousVisibility = Visible;
        Visible = false;
        AddEvent(new AssetUpdatedEvent(this));
    }

    public void UndoSale()
    {
        if (!IsSold)
            return;

        IsSold = false;
        DateSold = null;
        Visible = PreviousVisibility;
        PreviousVisibility = true;
        AddEvent(new AssetUpdatedEvent(this));
    }

    public decimal GetCurrentPrice() => Details switch
    {
        Details.BasicAssetDetails basic => basic.CurrentPrice,
        Details.RealEstateAssetDetails realEstate => realEstate.CurrentValue,
        Details.LeveragedPositionDetails leveraged => leveraged.CurrentPrice,
        Details.BtcLoanDetails btcLoan => btcLoan.CurrentBtcPriceInLoanCurrency,
        Details.BtcLendingDetails _ => 0,
        Details.LiquidityPoolDetails lp => lp.CurrentPrice,
        _ => 0
    };

    public decimal GetCurrentValue() => Details.CalculateCurrentValue(GetCurrentPrice());

    public string GetCurrencyCode() => Details switch
    {
        Details.BasicAssetDetails basic => basic.CurrencyCode,
        Details.RealEstateAssetDetails realEstate => realEstate.CurrencyCode,
        Details.LeveragedPositionDetails leveraged => leveraged.CurrencyCode,
        Details.BtcLoanDetails btcLoan => btcLoan.CurrencyCode,
        Details.BtcLendingDetails btcLending => btcLending.CurrencyCode,
        Details.LiquidityPoolDetails lp => lp.CurrencyCode,
        _ => "USD"
    };
}
