using System;
using System.Globalization;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Valt.Infra.Crawlers.Indicators;
using Valt.UI.Lang;
using Valt.UI.Views.Main.Tabs.Reports.Panels;
using Valt.UI.Views.Main.Tabs.Transactions.Models;

namespace Valt.Tests.UI.Screens;

[TestFixture]
public class IndicatorsPanelViewModelTests
{
    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        TransactionGridResources.InitializeForTesting();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void UpdateIndicatorsData_ShouldSetLastClosedDayFooterNote(bool isUpToDate)
    {
        var cache = Substitute.For<IIndicatorCache>();
        var logger = Substitute.For<ILogger<IndicatorsPanelViewModel>>();
        var vm = new IndicatorsPanelViewModel(cache, logger);

        var snapshot = new IndicatorSnapshot
        {
            LastUpdatedUtc = DateTime.UtcNow,
            IsUpToDate = isUpToDate,
            MayerMultiple = new MayerMultipleData(1.25m, 95000m, 76000m),
            FearAndGreed = new FearAndGreedData(55, "Greed")
        };

        vm.UpdateIndicatorsData(snapshot);

        Assert.Multiple(() =>
        {
            Assert.That(vm.IsLoading, Is.False);
            Assert.That(vm.Data.IsStale, Is.EqualTo(!isUpToDate));
            Assert.That(vm.Data.HasFooterNote, Is.True);
            Assert.That(vm.Data.FooterNote, Is.EqualTo(language.Reports_Disclaimer_LastClosedDay));
        });
    }

    [TestCase("en-US")]
    [TestCase("pt-BR")]
    [TestCase("es")]
    public void Localization_ReportsDisclaimerLastClosedDay_ShouldResolveNonEmptyInAllThreeLanguages(string cultureName)
    {
        var previousCulture = language.Culture;
        try
        {
            language.Culture = new CultureInfo(cultureName);

            Assert.That(language.Reports_Disclaimer_LastClosedDay, Is.Not.Null.And.Not.Empty);
        }
        finally
        {
            language.Culture = previousCulture;
        }
    }
}
