using System.Collections.Frozen;
using System.Collections.Immutable;
using LiteDB;
using Valt.Core.Common;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Categories;
using Valt.Infra.Modules.Budget.Transactions;
using Valt.Infra.Modules.DataSources.Bitcoin;
using Valt.Infra.Modules.DataSources.Fiat;

namespace Valt.Infra.Modules.Reports;

public sealed class LiveRateReportDataProvider : IReportDataProvider
{
    private readonly IReportDataProvider _inner;
    private readonly DateOnly _today;
    private readonly decimal? _liveBtcPriceUsd;
    private readonly IReadOnlyDictionary<string, decimal>? _liveFiatRates;

    public LiveRateReportDataProvider(
        IReportDataProvider inner,
        DateOnly today,
        decimal? liveBtcPriceUsd,
        IReadOnlyDictionary<string, decimal>? liveFiatRates)
    {
        _inner = inner;
        _today = today;
        _liveBtcPriceUsd = liveBtcPriceUsd;
        _liveFiatRates = liveFiatRates;
    }

    public FrozenDictionary<ObjectId, AccountEntity> Accounts => _inner.Accounts;
    public FrozenDictionary<ObjectId, CategoryEntity> Categories => _inner.Categories;
    public FrozenDictionary<DateOnly, ImmutableList<TransactionEntity>> TransactionsByDate => _inner.TransactionsByDate;
    public FrozenDictionary<DateOnly, ImmutableList<ObjectId>> AccountsByDate => _inner.AccountsByDate;
    public FrozenDictionary<DateOnly, BitcoinDataEntity> BtcRates => _inner.BtcRates;
    public FrozenDictionary<DateOnly, ImmutableList<FiatDataEntity>> FiatRates => _inner.FiatRates;
    public ImmutableList<TransactionEntity> AllTransactions => _inner.AllTransactions;
    public DateOnly MinTransactionDate => _inner.MinTransactionDate;
    public DateOnly MaxTransactionDate => _inner.MaxTransactionDate;

    public decimal GetUsdBitcoinPriceAt(DateOnly date)
    {
        if (date == _today && _liveBtcPriceUsd is > 0)
            return _liveBtcPriceUsd.Value;

        return _inner.GetUsdBitcoinPriceAt(date);
    }

    public decimal GetFiatRateAt(DateOnly date, FiatCurrency currency)
    {
        if (currency == FiatCurrency.Usd)
            return 1m;

        if (date == _today &&
            _liveFiatRates is not null &&
            _liveFiatRates.TryGetValue(currency.Code, out var rate) &&
            rate > 0)
        {
            return rate;
        }

        return _inner.GetFiatRateAt(date, currency);
    }
}
