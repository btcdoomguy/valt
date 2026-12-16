using Avalonia.Media;
using NSubstitute;
using Valt.UI.Services.LocalStorage;
using Valt.UI.Services.Theming;
using Valt.UI.Services.Theming.Themes;

namespace Valt.Tests.UI.Services;

[TestFixture]
public class ThemeServiceTests
{
    private const int ExpectedResourceCount = 136;

    private static readonly string[] ScalePrefixes =
    [
        "Accent",
        "Secondary",
        "Text",
        "Background",
        "Disabled",
        "Divider",
        "Icon",
        "SemanticInfo",
        "SemanticNegative",
        "SemanticPositive",
        "SemanticSpecial",
        "SemanticWarning"
    ];

    private static readonly int[] ScaleSteps = [100, 200, 300, 400, 500, 600, 700, 800, 900];

    [Test]
    public void ChristmasTheme_CreateResources_BuildsAllExpectedColorKeys()
    {
        // Act
        var resources = ThemeBuilder.Create(ChristmasTheme.Palette);

        // Assert
        Assert.That(resources.Count, Is.EqualTo(ExpectedResourceCount));

        foreach (var prefix in ScalePrefixes)
        {
            foreach (var step in ScaleSteps)
            {
                var key = $"{prefix}{step}Color";
                Assert.That(resources.ContainsKey(key), Is.True, $"Missing color resource key '{key}'.");
                Assert.That(resources[key], Is.TypeOf<Color>(), $"Resource '{key}' should be an Avalonia Color.");
            }
        }

        Assert.That(resources["Accent500Color"], Is.EqualTo(Color.Parse("#D92B42")));
        Assert.That(resources["Secondary500Color"], Is.EqualTo(Color.Parse("#1FA36B")));
        Assert.That(resources["Text100Color"], Is.EqualTo(Color.Parse("#FAFDFB")));
        Assert.That(resources["Background900Color"], Is.EqualTo(Color.Parse("#0E1914")));
        Assert.That(resources["TopBarButtonBackgroundColor"], Is.EqualTo(Color.Parse("#6E1120")));
        Assert.That(resources["LiveRatesBorderGradientStartColor"], Is.EqualTo(Color.Parse("#D92B42")));
        Assert.That(resources["LiveRatesBorderGradientEndColor"], Is.EqualTo(Color.Parse("#1FA36B")));
    }

    [Test]
    public void AvailableThemes_IncludesChristmas_AndAllThemesBuildValidResources()
    {
        // Arrange
        var localStorageService = Substitute.For<ILocalStorageService>();
        localStorageService.LoadTheme().Returns("Default");
        var themeService = new ThemeService(localStorageService);

        // Act
        var themes = themeService.AvailableThemes;
        var christmas = themes.FirstOrDefault(t => t.Name == "Christmas");

        // Assert
        Assert.That(christmas, Is.Not.Null);
        Assert.That(christmas!.DisplayName, Is.EqualTo("Christmas"));
        Assert.That(christmas.BaseTheme, Is.EqualTo("Dark"));

        var distinctNames = themes.Select(t => t.Name).Distinct().Count();
        Assert.That(distinctNames, Is.EqualTo(themes.Count), "All registered theme names should be unique.");

        foreach (var theme in themes)
        {
            var resources = theme.CreateResources();
            Assert.That(resources.Count, Is.EqualTo(ExpectedResourceCount), $"Theme '{theme.Name}' should produce {ExpectedResourceCount} resources.");
        }
    }

    [Test]
    public void SaveTheme_Christmas_PersistsToLocalStorage()
    {
        // Arrange
        var localStorageService = Substitute.For<ILocalStorageService>();
        localStorageService.LoadTheme().Returns("Default");
        var themeService = new ThemeService(localStorageService);

        // Act
        themeService.SaveTheme("Christmas");

        // Assert
        localStorageService.Received(1).ChangeThemeAsync("Christmas");
    }
}
