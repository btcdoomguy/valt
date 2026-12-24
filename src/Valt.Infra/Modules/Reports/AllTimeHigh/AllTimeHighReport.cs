using LiteDB;
using Valt.App.Modules.Assets.Contracts;
using Valt.App.Modules.Assets.DTOs;
using Valt.Core.Common;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Infra.Modules.Budget.Accounts;
using Valt.Infra.Modules.Budget.Transactions;

namespace Valt.Infra.Modules.Reports.AllTimeHigh;

internal class AllTimeHighReport : IAllTimeHighReport
{
    private readonly IClock _clock;
    private readonly IAssetQueries _assetQueries;

    public AllTimeHighReport(IClock clock, IAssetQueries assetQueries)
    {
        _clock = clock;
        _assetQueries = assetQueries;
    }

    public async Task<AllTimeHighData> GetAsync(FiatCurrency currency, IReportDataProvider provider)
    {
        if (provider.AllTransactions.Count == 0)
            throw new ApplicationException("No transactions found");

        // Discard the current day because rates are not closed yet
        var maxDate = _clock.GetCurrentLocalDate().AddDays(-1);

        var assets = await _assetQueries.GetNetWorthActiveAsync();
        var calculator = new Calculator(currency, provider, provider.MinTransactionDate, maxDate, assets);

        return await calculator.CalculateAsync();
    }

    public AllTimeHighData ApplyLiveWealth(AllTimeHighData baseline, decimal liveWealthInFiat, DateOnly today)
    {
        if (liveWealthInFiat > baseline.Value.Value && liveWealthInFiat > 0)
        {
            return baseline with
            {
                Date = today,
                Value = FiatValue.New(liveWealthInFiat),
                DeclineFromAth = 0m,
                DaysUnderWater = 0,
                MaxDrawdownDate = null,
                MaxDrawdownPercent = null,
                PostAthMinValue = null
            };
        }

        if (baseline.Value.Value > 0)
        {
            var daysUnderWater = Math.Max(0, today.DayNumber - baseline.Date.DayNumber);
            var declineFromAth = Math.Round(Math.Round(liveWealthInFiat / baseline.Value.Value - 1, 4) * 100, 2);

            var effectiveMin = baseline.PostAthMinValue ?? baseline.Value.Value;
            var maxDrawdownDate = baseline.MaxDrawdownDate;
            var maxDrawdownPercent = baseline.MaxDrawdownPercent;
            var postAthMin = baseline.PostAthMinValue;

            if (liveWealthInFiat < effectiveMin)
            {
                maxDrawdownDate = today;
                maxDrawdownPercent = declineFromAth;
                postAthMin = liveWealthInFiat;
            }

            return baseline with
            {
                DeclineFromAth = declineFromAth,
                DaysUnderWater = daysUnderWater,
                MaxDrawdownDate = maxDrawdownDate,
                MaxDrawdownPercent = maxDrawdownPercent,
                PostAthMinValue = postAthMin
            };
        }

        return baseline;
    }

    private class Calculator
    {
        private const decimal SatoshisPerBitcoin = 100_000_000m;

        private readonly FiatCurrency _currency;
        private readonly IReportDataProvider _provider;
        private readonly DateOnly _startDate;
        private readonly DateOnly _endDate;
        private readonly IReadOnlyList<AssetDTO> _assets;

        public Calculator(
            FiatCurrency currency,
            IReportDataProvider provider,
            DateOnly startDate,
            DateOnly endDate,
            IReadOnlyList<AssetDTO> assets)
        {
            _currency = currency;
            _provider = provider;
            _startDate = startDate;
            _endDate = endDate;
            _assets = assets;
        }

        public Task<AllTimeHighData> CalculateAsync()
        {
            var allTimeHighCurrentDate = DateOnly.MinValue;
            var allTimeHighCurrentFiatValue = decimal.Zero;
            var lastDayFiatValue = decimal.Zero;

            // Track max drawdown after ATH
            var maxDrawdownDate = DateOnly.MinValue;
            var maxDrawdownValue = decimal.MaxValue;

            var accountCurrentScanDateTotals = new Dictionary<ObjectId, decimal>();

            // Pre-compute transaction groups per date to avoid repeated Where() calls
            // Group by (Date, AccountId, IsFromAccount) for O(1) lookups
            var fromTransactionsByDateAndAccount = new Dictionary<(DateOnly, ObjectId), List<TransactionEntity>>();
            var toTransactionsByDateAndAccount = new Dictionary<(DateOnly, ObjectId), List<TransactionEntity>>();

            foreach (var (date, transactions) in _provider.TransactionsByDate)
            {
                foreach (var tx in transactions)
                {
                    var key = (date, tx.FromAccountId);
                    if (!fromTransactionsByDateAndAccount.TryGetValue(key, out var fromList))
                    {
                        fromList = new List<TransactionEntity>();
                        fromTransactionsByDateAndAccount[key] = fromList;
                    }
                    fromList.Add(tx);

                    if (tx.ToAccountId is not null)
                    {
                        var toKey = (date, tx.ToAccountId);
                        if (!toTransactionsByDateAndAccount.TryGetValue(toKey, out var toList))
                        {
                            toList = new List<TransactionEntity>();
                            toTransactionsByDateAndAccount[toKey] = toList;
                        }
                        toList.Add(tx);
                    }
                }
            }

            var currentScanDate = _startDate.AddDays(-1);
            while (currentScanDate < _endDate)
            {
                currentScanDate = currentScanDate.AddDays(1);
                if (_provider.AccountsByDate.TryGetValue(currentScanDate, out var accountsOfDate))
                {
                    foreach (var accountId in accountsOfDate)
                    {
                        var account = _provider.Accounts[accountId];

                        if (!accountCurrentScanDateTotals.ContainsKey(accountId))
                        {
                            accountCurrentScanDateTotals[accountId] =
                                account.AccountEntityType == AccountEntityType.Fiat
                                    ? account.InitialAmount
                                    : account.InitialAmount / SatoshisPerBitcoin;
                        }

                        // Use pre-grouped transactions for O(1) lookup
                        fromTransactionsByDateAndAccount.TryGetValue((currentScanDate, accountId), out var fromAccount);
                        toTransactionsByDateAndAccount.TryGetValue((currentScanDate, accountId), out var toAccount);

                        if (account.AccountEntityType == AccountEntityType.Bitcoin)
                        {
                            var change = (fromAccount?.Sum(x => x.FromSatAmount.GetValueOrDefault() / SatoshisPerBitcoin) ?? 0m);
                            change += (toAccount?.Sum(x => x.ToSatAmount.GetValueOrDefault() / SatoshisPerBitcoin) ?? 0m);

                            accountCurrentScanDateTotals[accountId] += change;
                        }
                        else
                        {
                            var change = (fromAccount?.Sum(x => x.FromFiatAmount.GetValueOrDefault()) ?? 0m);
                            change += (toAccount?.Sum(x => x.ToFiatAmount.GetValueOrDefault()) ?? 0m);

                            accountCurrentScanDateTotals[accountId] += change;
                        }
                    }
                }

                var dateTotal = 0m;
                foreach (var account in _provider.Accounts.Values)
                {
                    if (!accountCurrentScanDateTotals.ContainsKey(account.Id))
                        continue;

                    if (account.AccountEntityType == AccountEntityType.Bitcoin)
                    {
                        // Convert to USD, then to target fiat currency
                        var valueOnUsd =
                            accountCurrentScanDateTotals[account.Id] * _provider.GetUsdBitcoinPriceAt(currentScanDate);

                        dateTotal +=
                            _provider.GetFiatRateAt(currentScanDate, _currency) * valueOnUsd;
                    }
                    else
                    {
                        if (account.Currency == _currency.Code)
                        {
                            dateTotal += accountCurrentScanDateTotals[account.Id];
                        }
                        else
                        {
                            // Convert to USD, then to target fiat currency
                            var valueOnUsd =
                                accountCurrentScanDateTotals[account.Id] / _provider.GetFiatRateAt(currentScanDate,
                                    FiatCurrency.GetFromCode(account.Currency!));

                            dateTotal +=
                                _provider.GetFiatRateAt(currentScanDate, _currency) * valueOnUsd;
                        }
                    }
                }

                // Approximation: include active net-worth assets using their latest known value.
                // Historical asset prices are not available, so CurrentValue is applied for every
                // day the asset is active. This matches the dashboard's current-wealth definition.
                dateTotal += CalculateActiveAssetsValue(currentScanDate);

                if (currentScanDate == _endDate)
                    lastDayFiatValue = dateTotal;

                if (dateTotal > allTimeHighCurrentFiatValue)
                {
                    // New ATH found - reset max drawdown tracking
                    allTimeHighCurrentFiatValue = dateTotal;
                    allTimeHighCurrentDate = currentScanDate;
                    maxDrawdownValue = decimal.MaxValue;
                    maxDrawdownDate = DateOnly.MinValue;
                }
                else if (dateTotal < maxDrawdownValue)
                {
                    // New low after ATH - update max drawdown
                    maxDrawdownValue = dateTotal;
                    maxDrawdownDate = currentScanDate;
                }
            }

            var hasAccountsWithoutTransactions = _provider.Accounts.Values.Any(account => !accountCurrentScanDateTotals.ContainsKey(account.Id));

            // Guard against non-positive ATH (no wealth peak found). Without this guard,
            // declineFromAth would divide by zero and DaysUnderWater would be computed from
            // DateOnly.MinValue.
            int daysUnderWater;
            var declineFromAth = decimal.Zero;
            DateOnly? maxDrawdownDateResult = null;
            decimal? maxDrawdownPercent = null;
            decimal? postAthMinValue = null;

            if (allTimeHighCurrentFiatValue > 0)
            {
                declineFromAth = Math.Round((Math.Round(lastDayFiatValue / allTimeHighCurrentFiatValue - 1, 4) * 100), 2);
                daysUnderWater = _endDate.DayNumber - allTimeHighCurrentDate.DayNumber;

                if (maxDrawdownDate != DateOnly.MinValue && maxDrawdownValue < allTimeHighCurrentFiatValue)
                {
                    maxDrawdownDateResult = maxDrawdownDate;
                    maxDrawdownPercent = Math.Round((Math.Round(maxDrawdownValue / allTimeHighCurrentFiatValue - 1, 4) * 100), 2);
                    postAthMinValue = maxDrawdownValue;
                }
            }
            else
            {
                allTimeHighCurrentDate = _endDate;
                allTimeHighCurrentFiatValue = decimal.Zero;
                daysUnderWater = 0;
            }

            return Task.FromResult(new AllTimeHighData(allTimeHighCurrentDate, _currency,
                allTimeHighCurrentFiatValue, declineFromAth)
            {
                HasAccountsWithoutTransactions = hasAccountsWithoutTransactions,
                MaxDrawdownDate = maxDrawdownDateResult,
                MaxDrawdownPercent = maxDrawdownPercent,
                DaysUnderWater = daysUnderWater,
                PostAthMinValue = postAthMinValue
            });
        }

        private decimal CalculateActiveAssetsValue(DateOnly currentScanDate)
        {
            var total = 0m;

            foreach (var asset in _assets)
            {
                if (!asset.IncludeInNetWorth)
                    continue;

                var assetCreatedAt = DateOnly.FromDateTime(asset.CreatedAt);
                if (assetCreatedAt > currentScanDate)
                    continue;

                if (asset.DateSold.HasValue && currentScanDate > asset.DateSold.Value)
                    continue;

                var assetValue = asset.CurrentValue;
                if (assetValue == 0)
                    continue;

                if (IsBtcCurrency(asset.CurrencyCode))
                {
                    // Convert BTC/SATS value to USD, then to target fiat currency.
                    // SATS are denominated in satoshis, so normalize to BTC first.
                    var valueInBtc = string.Equals(asset.CurrencyCode, "SATS", StringComparison.OrdinalIgnoreCase)
                        ? assetValue / SatoshisPerBitcoin
                        : assetValue;
                    var valueOnUsd = valueInBtc * _provider.GetUsdBitcoinPriceAt(currentScanDate);
                    total += _provider.GetFiatRateAt(currentScanDate, _currency) * valueOnUsd;
                }
                else
                {
                    // Convert fiat value to USD, then to target fiat currency
                    var sourceCurrency = FiatCurrency.GetFromCode(asset.CurrencyCode);
                    var valueOnUsd = assetValue / _provider.GetFiatRateAt(currentScanDate, sourceCurrency);
                    total += _provider.GetFiatRateAt(currentScanDate, _currency) * valueOnUsd;
                }
            }

            return total;
        }

        private static bool IsBtcCurrency(string currencyCode)
        {
            return string.Equals(currencyCode, "BTC", StringComparison.OrdinalIgnoreCase)
                || string.Equals(currencyCode, "SATS", StringComparison.OrdinalIgnoreCase);
        }
    }
}
