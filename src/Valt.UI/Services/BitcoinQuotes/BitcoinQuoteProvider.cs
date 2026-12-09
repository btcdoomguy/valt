using System;
using System.Collections.Generic;
using Valt.UI.Lang;

namespace Valt.UI.Services.BitcoinQuotes;

public sealed class BitcoinQuoteProvider : IBitcoinQuoteProvider
{
    private readonly Func<int, int> _randomNext;

    private static readonly IReadOnlyList<BitcoinQuoteEntry> QuoteCatalog =
    [
        new(nameof(language.BitcoinQuote_01), () => language.BitcoinQuote_01, "Satoshi Nakamoto"),
        new(nameof(language.BitcoinQuote_02), () => language.BitcoinQuote_02, "Satoshi Nakamoto"),
        new(nameof(language.BitcoinQuote_03), () => language.BitcoinQuote_03, "Satoshi Nakamoto"),
        new(nameof(language.BitcoinQuote_04), () => language.BitcoinQuote_04, "Satoshi Nakamoto"),
        new(nameof(language.BitcoinQuote_05), () => language.BitcoinQuote_05, "Hal Finney"),
        new(nameof(language.BitcoinQuote_06), () => language.BitcoinQuote_06, "Hal Finney"),
        new(nameof(language.BitcoinQuote_07), () => language.BitcoinQuote_07, "Hal Finney"),
        new(nameof(language.BitcoinQuote_08), () => language.BitcoinQuote_08, "Hal Finney"),
        new(nameof(language.BitcoinQuote_09), () => language.BitcoinQuote_09, "Adam Back"),
        new(nameof(language.BitcoinQuote_10), () => language.BitcoinQuote_10, "Adam Back"),
        new(nameof(language.BitcoinQuote_11), () => language.BitcoinQuote_11, "Adam Back"),
        new(nameof(language.BitcoinQuote_12), () => language.BitcoinQuote_12, "Adam Back"),
        new(nameof(language.BitcoinQuote_13), () => language.BitcoinQuote_13, "Mircea Popescu"),
        new(nameof(language.BitcoinQuote_14), () => language.BitcoinQuote_14, "Mircea Popescu"),
        new(nameof(language.BitcoinQuote_15), () => language.BitcoinQuote_15, "Mircea Popescu"),
        new(nameof(language.BitcoinQuote_16), () => language.BitcoinQuote_16, "GameKyuubi"),
        new(nameof(language.BitcoinQuote_17), () => language.BitcoinQuote_17, "Andreas Antonopoulos"),
        new(nameof(language.BitcoinQuote_18), () => language.BitcoinQuote_18, "Saifedean Ammous"),
        new(nameof(language.BitcoinQuote_19), () => language.BitcoinQuote_19, "Saifedean Ammous"),
    ];

    public BitcoinQuoteProvider(Func<int, int>? randomNext = null)
    {
        _randomNext = randomNext ?? Random.Shared.Next;
    }

    public int Count => QuoteCatalog.Count;

    public IReadOnlyList<BitcoinQuoteEntry> Quotes => QuoteCatalog;

    public int PickNextIndex(int? previousIndex = null)
    {
        if (Count <= 1)
            return 0;

        if (previousIndex is >= 0 && previousIndex.Value < Count)
        {
            var candidate = _randomNext(Count - 1);
            return candidate >= previousIndex.Value ? candidate + 1 : candidate;
        }

        return _randomNext(Count);
    }

    public string FormatQuote(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

        var entry = QuoteCatalog[index];
        var phrase = entry.GetPhrase();
        return $"\"{phrase}\" - {entry.Author}";
    }
}
