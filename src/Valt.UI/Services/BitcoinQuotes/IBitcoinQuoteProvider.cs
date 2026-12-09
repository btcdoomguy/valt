using System;
using System.Collections.Generic;

namespace Valt.UI.Services.BitcoinQuotes;

public sealed record BitcoinQuoteEntry(string ResourceKey, Func<string> GetPhrase, string Author);

public interface IBitcoinQuoteProvider
{
    int Count { get; }
    IReadOnlyList<BitcoinQuoteEntry> Quotes { get; }
    int PickNextIndex(int? previousIndex = null);
    string FormatQuote(int index);
}
