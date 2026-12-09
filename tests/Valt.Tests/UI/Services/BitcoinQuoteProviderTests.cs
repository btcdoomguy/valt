using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.App.Kernel.Queries;
using Valt.Core.Kernel.Abstractions.Time;
using Valt.Infra.Crawlers.HistoricPriceCrawlers;
using Valt.Infra.DataAccess;
using Valt.Infra.Kernel.BackgroundJobs;
using Valt.Infra.Mcp.Server;
using Valt.Infra.Services.CsvExport;
using Valt.Infra.Settings;
using Valt.UI.Lang;
using Valt.UI.Services;
using Valt.UI.Services.BitcoinQuotes;
using Valt.UI.Services.LocalStorage;
using Valt.UI.State;
using Valt.UI.State.Events;
using Valt.UI.UserControls;
using Valt.UI.Views.Main;
using Valt.UI.Views.Main.Controls;

namespace Valt.Tests.UI.Services;

[TestFixture]
public class BitcoinQuoteProviderTests
{
    [Test]
    public void Catalog_ShouldContain19QuotesWithExpectedAuthors()
    {
        var provider = new BitcoinQuoteProvider();

        Assert.That(provider.Count, Is.EqualTo(19));
        Assert.That(provider.Quotes, Has.Count.EqualTo(19));

        var countsByAuthor = provider.Quotes
            .GroupBy(q => q.Author)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.That(countsByAuthor["Satoshi Nakamoto"], Is.EqualTo(4));
        Assert.That(countsByAuthor["Hal Finney"], Is.EqualTo(4));
        Assert.That(countsByAuthor["Adam Back"], Is.EqualTo(4));
        Assert.That(countsByAuthor["Mircea Popescu"], Is.EqualTo(3));
        Assert.That(countsByAuthor["GameKyuubi"], Is.EqualTo(1));
        Assert.That(countsByAuthor["Andreas Antonopoulos"], Is.EqualTo(1));
        Assert.That(countsByAuthor["Saifedean Ammous"], Is.EqualTo(2));
        Assert.That(countsByAuthor.Count, Is.EqualTo(7));
    }

    [Test]
    public void FormatQuote_ShouldFormatEveryQuoteAsQuotedPhraseDashAuthor()
    {
        var previousCulture = language.Culture;
        try
        {
            language.Culture = new CultureInfo("en-US");
            var provider = new BitcoinQuoteProvider();

            for (var i = 0; i < provider.Count; i++)
            {
                var entry = provider.Quotes[i];
                var formatted = provider.FormatQuote(i);
                var expected = $"\"{entry.GetPhrase()}\" - {entry.Author}";

                Assert.That(formatted, Is.EqualTo(expected));
                Assert.That(formatted, Does.StartWith("\""));
                Assert.That(formatted, Does.EndWith($"\" - {entry.Author}"));
            }
        }
        finally
        {
            language.Culture = previousCulture;
        }
    }

    [TestCase(-1)]
    [TestCase(19)]
    [TestCase(100)]
    public void FormatQuote_WhenIndexOutOfRange_ShouldThrowArgumentOutOfRangeException(int invalidIndex)
    {
        var provider = new BitcoinQuoteProvider();

        Assert.Throws<ArgumentOutOfRangeException>(() => provider.FormatQuote(invalidIndex));
    }

    [Test]
    public void PickNextIndex_ShouldNeverReturnPreviousIndexAcrossAllIndicesAndRngOutputs()
    {
        const int count = 19;

        for (var previousIndex = 0; previousIndex < count; previousIndex++)
        {
            for (var rngValue = 0; rngValue < count - 1; rngValue++)
            {
                var captured = rngValue;
                var provider = new BitcoinQuoteProvider(_ => captured);

                var nextIndex = provider.PickNextIndex(previousIndex);

                Assert.That(nextIndex, Is.InRange(0, count - 1));
                Assert.That(nextIndex, Is.Not.EqualTo(previousIndex));
            }
        }
    }

    [Test]
    public void PickNextIndex_WhenPreviousIndexIsNull_ShouldReturnValidIndex()
    {
        var provider = new BitcoinQuoteProvider(max => max - 1);

        var nextIndex = provider.PickNextIndex();

        Assert.That(nextIndex, Is.EqualTo(provider.Count - 1));
    }

    [Test]
    public void AllQuotes_ShouldResolveInEnglishPortugueseAndSpanish()
    {
        var previousCulture = language.Culture;
        try
        {
            var provider = new BitcoinQuoteProvider();
            var enPhrases = new string[provider.Count];
            var ptPhrases = new string[provider.Count];
            var esPhrases = new string[provider.Count];

            language.Culture = new CultureInfo("en-US");
            for (var i = 0; i < provider.Count; i++)
                enPhrases[i] = provider.Quotes[i].GetPhrase();

            language.Culture = new CultureInfo("pt-BR");
            for (var i = 0; i < provider.Count; i++)
                ptPhrases[i] = provider.Quotes[i].GetPhrase();

            language.Culture = new CultureInfo("es");
            for (var i = 0; i < provider.Count; i++)
                esPhrases[i] = provider.Quotes[i].GetPhrase();

            for (var i = 0; i < provider.Count; i++)
            {
                Assert.That(enPhrases[i], Is.Not.Null.And.Not.Empty, $"en-US missing for index {i}");
                Assert.That(ptPhrases[i], Is.Not.Null.And.Not.Empty, $"pt-BR missing for index {i}");
                Assert.That(esPhrases[i], Is.Not.Null.And.Not.Empty, $"es missing for index {i}");
                Assert.That(ptPhrases[i], Is.Not.EqualTo(enPhrases[i]), $"pt-BR not translated for index {i}");
                Assert.That(esPhrases[i], Is.Not.EqualTo(enPhrases[i]), $"es not translated for index {i}");
            }
        }
        finally
        {
            language.Culture = previousCulture;
        }
    }

    [Test]
    public void MainViewModel_ShouldInitializeRotateRefreshOnCultureChangeAndDisposeCleanly()
    {
        var previousCulture = language.Culture;
        MainViewModel? viewModel = null;

        try
        {
            language.Culture = new CultureInfo("en-US");

            var callCount = 0;
            var provider = new BitcoinQuoteProvider(_ =>
            {
                // First call (initial pick, previousIndex=null) -> 0
                // Second call (RotateQuote, previousIndex=0) -> candidate 0 -> shifted to 1
                var value = callCount == 0 ? 0 : 0;
                callCount++;
                return value;
            });

            viewModel = CreateMainViewModel(provider);

            Assert.That(MainViewModel.QuoteRotationInterval, Is.EqualTo(TimeSpan.FromMinutes(5)));

            var initialEnglishQuote = provider.FormatQuote(0);
            Assert.That(viewModel.CurrentQuote, Is.EqualTo(initialEnglishQuote));

            // Rotate should pick a different quote (index 1)
            viewModel.RotateQuote();
            var rotatedEnglishQuote = provider.FormatQuote(1);
            Assert.That(viewModel.CurrentQuote, Is.EqualTo(rotatedEnglishQuote));
            Assert.That(viewModel.CurrentQuote, Is.Not.EqualTo(initialEnglishQuote));

            // Clicking the quote via NextQuoteCommand should pick a new non-repeating quote (index 0)
            viewModel.NextQuoteCommand.Execute(null);
            Assert.That(viewModel.CurrentQuote, Is.EqualTo(initialEnglishQuote));
            Assert.That(viewModel.CurrentQuote, Is.Not.EqualTo(rotatedEnglishQuote));

            // Rotate back to index 1 for the culture-switch check
            viewModel.NextQuoteCommand.Execute(null);
            Assert.That(viewModel.CurrentQuote, Is.EqualTo(rotatedEnglishQuote));

            // Switching culture + sending CultureChangedMessage should refresh the SAME quote (index 1)
            language.Culture = new CultureInfo("pt-BR");
            WeakReferenceMessenger.Default.Send(new CultureChangedMessage("pt-BR"));

            var rotatedPortugueseQuote = provider.FormatQuote(1);
            Assert.That(viewModel.CurrentQuote, Is.EqualTo(rotatedPortugueseQuote));
            Assert.That(viewModel.CurrentQuote, Is.Not.EqualTo(rotatedEnglishQuote));
            Assert.That(viewModel.CurrentQuote, Does.EndWith(" - Satoshi Nakamoto"));

            // Dispose should cleanly dispose timer and unregister messenger
            Assert.DoesNotThrow(() => viewModel.Dispose());

            // Subsequent CultureChangedMessage after Dispose should not mutate CurrentQuote
            language.Culture = new CultureInfo("es");
            WeakReferenceMessenger.Default.Send(new CultureChangedMessage("es"));
            Assert.That(viewModel.CurrentQuote, Is.EqualTo(rotatedPortugueseQuote));
        }
        finally
        {
            viewModel?.Dispose();
            language.Culture = previousCulture;
        }
    }

    private static MainViewModel CreateMainViewModel(IBitcoinQuoteProvider quoteProvider)
    {
        var pageFactory = Substitute.For<IPageFactory>();
        var modalLauncher = Substitute.For<IModalLauncher>();
        var dbLifecycle = Substitute.For<IDatabaseLifecycleService>();
        var localDatabase = Substitute.For<ILocalDatabase>();
        var priceDatabase = Substitute.For<IPriceDatabase>();
        var localHistoricalPriceProvider = Substitute.For<ILocalHistoricalPriceProvider>();
        var notificationPublisher = Substitute.For<INotificationPublisher>();
        var queryDispatcher = Substitute.For<IQueryDispatcher>();
        var currencySettings = new CurrencySettings(localDatabase, notificationPublisher);
        var backgroundJobManager = new BackgroundJobManager([]);
        var liveRatesViewModel = new LiveRatesViewModel();
        var updateIndicatorViewModel = new UpdateIndicatorViewModel();
        var ratesState = new RatesState();
        var liveRateState = new LiveRateState(
            currencySettings,
            localDatabase,
            priceDatabase,
            localHistoricalPriceProvider,
            ratesState,
            Substitute.For<ILogger<LiveRateState>>());
        var csvExportService = Substitute.For<ICsvExportService>();
        var clock = Substitute.For<IClock>();
        var logger = Substitute.For<ILogger<MainViewModel>>();
        var secureMode = new SecureModeState();
        var mcpServerState = new McpServerState();
        var mcpServerService = Substitute.For<McpServerService>(
            mcpServerState,
            localDatabase,
            Substitute.For<IServiceProvider>(),
            Substitute.For<ILogger<McpServerService>>());
        var displaySettings = new DisplaySettings(localDatabase, notificationPublisher);
        var tabRefreshState = new TabRefreshState();
        var localStorageService = Substitute.For<ILocalStorageService>();
        var accountsTotalState = new AccountsTotalState(
            currencySettings,
            ratesState,
            new CustomBtcPriceState(),
            queryDispatcher,
            Substitute.For<ILogger<AccountsTotalState>>());
        var filterState = new FilterState();

        return new MainViewModel(
            pageFactory,
            modalLauncher,
            dbLifecycle,
            currencySettings,
            backgroundJobManager,
            liveRatesViewModel,
            updateIndicatorViewModel,
            liveRateState,
            csvExportService,
            clock,
            logger,
            secureMode,
            mcpServerService,
            mcpServerState,
            displaySettings,
            tabRefreshState,
            localStorageService,
            accountsTotalState,
            filterState,
            quoteProvider);
    }
}
