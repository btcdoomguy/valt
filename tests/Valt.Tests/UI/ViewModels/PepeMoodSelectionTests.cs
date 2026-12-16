using NSubstitute;
using Valt.App.Kernel.Notifications;
using Valt.Infra.Settings;
using Valt.UI.Views.Main;

namespace Valt.Tests.UI.ViewModels;

[TestFixture]
public class PepeMoodSelectionTests
{
    private const decimal PreviousPrice = 100_000m;

    [TestCase(94_000, "veryunhappy.webp")]
    [TestCase(95_000, "veryunhappy.webp")]
    [TestCase(96_000, "unhappy.webp")]
    [TestCase(97_000, "unhappy.webp")]
    [TestCase(97_001, null)]
    [TestCase(99_000, null)]
    [TestCase(100_000, null)]
    [TestCase(100_001, null)]
    [TestCase(101_000, null)]
    [TestCase(102_999, null)]
    [TestCase(103_000, "happy.webp")]
    [TestCase(104_000, "happy.webp")]
    [TestCase(105_000, "veryhappy.webp")]
    [TestCase(106_000, "veryhappy.webp")]
    public void ResolvePepeAssetName_WhenAlwaysShowPepeIsFalse_HidesPepeWithinNeutralRange(
        decimal currentPrice,
        string? expectedAsset)
    {
        var result = MainViewModel.ResolvePepeAssetName(currentPrice, PreviousPrice, alwaysShowPepe: false);

        Assert.That(result, Is.EqualTo(expectedAsset));
    }

    [TestCase(94_000, "veryunhappy.webp")]
    [TestCase(95_000, "veryunhappy.webp")]
    [TestCase(96_000, "unhappy.webp")]
    [TestCase(97_000, "unhappy.webp")]
    [TestCase(97_001, "bored.webp")]
    [TestCase(99_000, "bored.webp")]
    [TestCase(100_000, "bored.webp")]
    [TestCase(100_001, "relaxed.webp")]
    [TestCase(101_000, "relaxed.webp")]
    [TestCase(102_999, "relaxed.webp")]
    [TestCase(103_000, "happy.webp")]
    [TestCase(104_000, "happy.webp")]
    [TestCase(105_000, "veryhappy.webp")]
    [TestCase(106_000, "veryhappy.webp")]
    public void ResolvePepeAssetName_WhenAlwaysShowPepeIsTrue_ShowsBoredAndRelaxedInNeutralRange(
        decimal currentPrice,
        string expectedAsset)
    {
        var result = MainViewModel.ResolvePepeAssetName(currentPrice, PreviousPrice, alwaysShowPepe: true);

        Assert.That(result, Is.EqualTo(expectedAsset));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ResolvePepeAssetName_WhenPricesAreMissingOrNonPositive_ReturnsNull(bool alwaysShowPepe)
    {
        Assert.Multiple(() =>
        {
            Assert.That(MainViewModel.ResolvePepeAssetName(100_000m, null, alwaysShowPepe), Is.Null);
            Assert.That(MainViewModel.ResolvePepeAssetName(100_000m, 0m, alwaysShowPepe), Is.Null);
            Assert.That(MainViewModel.ResolvePepeAssetName(100_000m, -1m, alwaysShowPepe), Is.Null);
            Assert.That(MainViewModel.ResolvePepeAssetName(0m, 100_000m, alwaysShowPepe), Is.Null);
            Assert.That(MainViewModel.ResolvePepeAssetName(-1m, 100_000m, alwaysShowPepe), Is.Null);
        });
    }

    [TestFixture]
    public class DisplaySettingsAlwaysShowPepePersistenceTests : DatabaseTest
    {
        [Test]
        public void AlwaysShowPepe_DefaultsToFalse_OnFreshInstanceAndEmptyDatabase()
        {
            var publisher = Substitute.For<INotificationPublisher>();
            var settings = new DisplaySettings(_localDatabase, publisher);

            Assert.That(settings.AlwaysShowPepe, Is.False);

            settings.Load();

            Assert.That(settings.AlwaysShowPepe, Is.False);
        }

        [Test]
        public void AlwaysShowPepe_RoundTripsTrueAndFalse_AndPublishesSettingsChangedMessage()
        {
            var publisher = Substitute.For<INotificationPublisher>();
            var settings = new DisplaySettings(_localDatabase, publisher);
            settings.Load();

            settings.AlwaysShowPepe = true;
            settings.Save();

            publisher.Received(1).PublishAsync(
                Arg.Is<SettingsChangedMessage>(m => m.PropertyName == nameof(DisplaySettings.AlwaysShowPepe)));

            var reloadedTrue = new DisplaySettings(_localDatabase, Substitute.For<INotificationPublisher>());
            reloadedTrue.Load();
            Assert.That(reloadedTrue.AlwaysShowPepe, Is.True);

            var publisher2 = Substitute.For<INotificationPublisher>();
            var settingsToDisable = new DisplaySettings(_localDatabase, publisher2);
            settingsToDisable.Load();
            publisher2.ClearReceivedCalls();
            settingsToDisable.AlwaysShowPepe = false;
            settingsToDisable.Save();

            publisher2.Received(1).PublishAsync(
                Arg.Is<SettingsChangedMessage>(m => m.PropertyName == nameof(DisplaySettings.AlwaysShowPepe)));

            var reloadedFalse = new DisplaySettings(_localDatabase, Substitute.For<INotificationPublisher>());
            reloadedFalse.Load();
            Assert.That(reloadedFalse.AlwaysShowPepe, Is.False);
        }
    }
}
