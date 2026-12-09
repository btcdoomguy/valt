using System.Globalization;
using NSubstitute;
using Valt.UI.Helpers;
using Valt.UI.Lang;
using Valt.UI.Services.LocalStorage;
using Valt.UI.Views.Main.Modals.CreateDatabase;

namespace Valt.Tests.UI.Screens;

[TestFixture]
public class CreateDatabaseViewModelTests
{
    private CultureInfo? _originalLanguageCulture;
    private CultureInfo _originalCurrentCulture = null!;
    private CultureInfo _originalCurrentUiCulture = null!;

    [SetUp]
    public void SetUp()
    {
        _originalLanguageCulture = language.Culture;
        _originalCurrentCulture = CultureInfo.CurrentCulture;
        _originalCurrentUiCulture = CultureInfo.CurrentUICulture;

        var enUs = CultureInfo.GetCultureInfo("en-US");
        language.Culture = enUs;
        CultureInfo.CurrentCulture = enUs;
        CultureInfo.CurrentUICulture = enUs;
    }

    [TearDown]
    public void TearDown()
    {
        language.Culture = _originalLanguageCulture;
        CultureInfo.CurrentCulture = _originalCurrentCulture;
        CultureInfo.CurrentUICulture = _originalCurrentUiCulture;
    }

    private static CreateDatabaseViewModel CreateSut(string? appCulture = "en-US")
    {
        if (appCulture is null)
        {
            return new CreateDatabaseViewModel();
        }

        var localStorage = Substitute.For<ILocalStorageService>();
        localStorage.LoadCulture().Returns(appCulture);
        return new CreateDatabaseViewModel(localStorage);
    }

    private static void PopulateValidStep1(CreateDatabaseViewModel vm)
    {
        vm.Path = "/tmp/my-budget.valt";
        vm.Password = "secret123";
        vm.ConfirmPassword = "secret123";
    }

    #region Initial State

    [Test]
    public void InitialState_StartsOnStep1WithExpectedDefaults()
    {
        var vm = CreateSut();

        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));
        Assert.That(vm.IsStep1, Is.True);
        Assert.That(vm.IsStep2, Is.False);
        Assert.That(vm.IsStep3, Is.False);
        Assert.That(vm.IsStep1Completed, Is.False);
        Assert.That(vm.IsStep2Completed, Is.False);
        Assert.That(vm.CanGoBack, Is.False);
        Assert.That(vm.IsFinalStep, Is.False);
        Assert.That(vm.NextButtonText, Is.EqualTo(language.CreateDatabase_Next));
        Assert.That(vm.NextButtonIcon, Is.EqualTo("\uE5C8"));
        Assert.That(vm.SelectedFiatCurrencies.Select(c => c.Code), Is.EquivalentTo(new[] { "BRL", "EUR" }));
        Assert.That(vm.HasPathError, Is.False);
        Assert.That(vm.HasPasswordError, Is.False);
        Assert.That(vm.HasConfirmPasswordError, Is.False);
    }

    #endregion

    #region Step 1 Validation & Cross-Field Revalidation (SC-2, D-04)

    [Test]
    public void GoNext_OnStep1WithAllEmptyFields_StaysOnStep1AndSetsLocalizedInlineErrors()
    {
        var vm = CreateSut();

        vm.GoNextCommand.Execute(null);

        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));
        Assert.That(vm.HasPathError, Is.True);
        Assert.That(vm.PathError, Is.EqualTo(language.CreateDatabase_Validation_PathRequired));
        Assert.That(vm.HasPasswordError, Is.True);
        Assert.That(vm.PasswordError, Is.EqualTo(language.CreateDatabase_Validation_PasswordRequired));
        Assert.That(vm.HasConfirmPasswordError, Is.True);
        Assert.That(vm.ConfirmPasswordError, Is.EqualTo(language.CreateDatabase_Validation_ConfirmPasswordRequired));
    }

    [Test]
    public void GoNext_OnStep1WithShortPassword_StaysOnStep1AndSetsMinLengthError()
    {
        var vm = CreateSut();
        vm.Path = "/tmp/test.valt";
        vm.Password = "12345";
        vm.ConfirmPassword = "12345";

        vm.GoNextCommand.Execute(null);

        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));
        Assert.That(vm.HasPathError, Is.False);
        Assert.That(vm.HasPasswordError, Is.True);
        Assert.That(vm.PasswordError, Is.EqualTo(language.CreateDatabase_Validation_PasswordMinLength));
        Assert.That(vm.HasConfirmPasswordError, Is.False);
    }

    [Test]
    public void GoNext_OnStep1WithMismatchedPasswords_StaysOnStep1AndSetsMismatchError()
    {
        var vm = CreateSut();
        vm.Path = "/tmp/test.valt";
        vm.Password = "secret123";
        vm.ConfirmPassword = "different123";

        vm.GoNextCommand.Execute(null);

        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));
        Assert.That(vm.HasPathError, Is.False);
        Assert.That(vm.HasPasswordError, Is.False);
        Assert.That(vm.HasConfirmPasswordError, Is.True);
        Assert.That(vm.ConfirmPasswordError, Is.EqualTo(language.CreateDatabase_Validation_PasswordsDoNotMatch));
    }

    [Test]
    public void EditingPasswordAfterConfirmPassword_ReevaluatesPasswordMatchAndClearsWhenFixed()
    {
        var vm = CreateSut();
        PopulateValidStep1(vm);

        // Changing Password after ConfirmPassword is already set triggers mismatch inline error
        vm.Password = "updated123";

        Assert.That(vm.HasConfirmPasswordError, Is.True);
        Assert.That(vm.ConfirmPasswordError, Is.EqualTo(language.CreateDatabase_Validation_PasswordsDoNotMatch));

        // Attempting to advance while mismatched stays blocked on Step 1
        vm.GoNextCommand.Execute(null);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));

        // Fixing ConfirmPassword clears error and allows advancing
        vm.ConfirmPassword = "updated123";
        Assert.That(vm.HasConfirmPasswordError, Is.False);
        Assert.That(vm.ConfirmPasswordError, Is.Null);

        vm.GoNextCommand.Execute(null);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Language));
    }

    #endregion

    #region Wizard Navigation & Cancel (SC-1, D-01, D-02)

    [Test]
    public void Navigation_AdvancesThroughAllStepsAndNavigatesBackCleanly()
    {
        var vm = CreateSut();
        PopulateValidStep1(vm);

        // Step 1 -> Step 2
        vm.GoNextCommand.Execute(null);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Language));
        Assert.That(vm.IsStep2, Is.True);
        Assert.That(vm.IsStep1Completed, Is.True);
        Assert.That(vm.IsStep2Completed, Is.False);
        Assert.That(vm.CanGoBack, Is.True);
        Assert.That(vm.IsFinalStep, Is.False);
        Assert.That(vm.NextButtonText, Is.EqualTo(language.CreateDatabase_Next));
        Assert.That(vm.NextButtonIcon, Is.EqualTo("\uE5C8"));

        // Step 2 -> Step 3
        vm.GoNextCommand.Execute(null);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Currencies));
        Assert.That(vm.IsStep3, Is.True);
        Assert.That(vm.IsStep1Completed, Is.True);
        Assert.That(vm.IsStep2Completed, Is.True);
        Assert.That(vm.CanGoBack, Is.True);
        Assert.That(vm.IsFinalStep, Is.True);
        Assert.That(vm.NextButtonText, Is.EqualTo(language.CreateDatabase_Finish));
        Assert.That(vm.NextButtonIcon, Is.EqualTo("\uE5CA"));

        // Step 3 -> Step 2 -> Step 1 via GoBack
        vm.GoBackCommand.Execute(null);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Language));

        vm.GoBackCommand.Execute(null);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));
        Assert.That(vm.CanGoBack, Is.False);

        // GoBack on Step 1 is a safe no-op
        vm.GoBackCommand.Execute(null);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));
    }

    [Test]
    public void GoToStep_AllowsBackwardNavigationToCompletedSteps_BlocksForwardJumps()
    {
        var vm = CreateSut();

        // Forward jump from Step 1 is blocked
        vm.GoToStepCommand.Execute(CreateDatabaseStep.Currencies);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));

        vm.GoToStepCommand.Execute(CreateDatabaseStep.Language);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));

        // Advance to Step 3 with valid inputs
        PopulateValidStep1(vm);
        vm.GoNextCommand.Execute(null);
        vm.GoNextCommand.Execute(null);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Currencies));

        // Backward jump from Step 3 to Step 1 succeeds
        vm.GoToStepCommand.Execute(CreateDatabaseStep.Database);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));
    }

    [Test]
    public void CancelAndCloseEmpty_InvokeCloseWindowWithoutInvokingCloseDialog()
    {
        var vm = CreateSut();
        var closeWindowCount = 0;
        var closeDialogCount = 0;
        vm.CloseWindow = () => closeWindowCount++;
        vm.CloseDialog = _ => closeDialogCount++;

        vm.CancelCommand.Execute(null);
        Assert.That(closeWindowCount, Is.EqualTo(1));
        Assert.That(closeDialogCount, Is.EqualTo(0));

        vm.CloseEmptyCommand.Execute(null);
        Assert.That(closeWindowCount, Is.EqualTo(2));
        Assert.That(closeDialogCount, Is.EqualTo(0));
    }

    #endregion

    #region App Language Preselection (SC-3, D-05)

    [TestCase("pt-BR", "pt-BR")]
    [TestCase("pt-PT", "pt-BR")]
    [TestCase("es", "es")]
    [TestCase("es-AR", "es")]
    [TestCase("en-US", "en-US")]
    [TestCase("fr-FR", "en-US")]
    public void Constructor_PreselectsLanguageFromLocalStorageOverCurrentCulture(string storedCulture, string expectedLanguage)
    {
        // Set CurrentCulture to something intentionally different from storedCulture
        var contrastingCulture = storedCulture.StartsWith("pt", StringComparison.OrdinalIgnoreCase)
            ? CultureInfo.GetCultureInfo("en-US")
            : CultureInfo.GetCultureInfo("pt-BR");
        CultureInfo.CurrentCulture = contrastingCulture;
        CultureInfo.CurrentUICulture = contrastingCulture;
        language.Culture = contrastingCulture;

        var vm = CreateSut(storedCulture);

        Assert.That(vm.SelectedLanguage, Is.EqualTo(expectedLanguage));
    }

    [Test]
    public void ResolveDefaultLanguage_WhenAppCultureNull_FallsBackThroughLanguageCultureAndUiCulture()
    {
        language.Culture = CultureInfo.GetCultureInfo("pt-BR");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        Assert.That(CreateDatabaseViewModel.ResolveDefaultLanguage(null), Is.EqualTo("pt-BR"));

        language.Culture = null;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        Assert.That(CreateDatabaseViewModel.ResolveDefaultLanguage(null), Is.EqualTo("es"));

        language.Culture = null;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-PT");
        Assert.That(CreateDatabaseViewModel.ResolveDefaultLanguage(null), Is.EqualTo("pt-BR"));
    }

    #endregion

    #region Finish Response Contract & Defensive Validation (SC-4)

    [Test]
    public void GoNext_OnStep3_EmitsExpectedResponseWithUsdFirst()
    {
        var vm = CreateSut("pt-BR");
        PopulateValidStep1(vm);
        vm.SelectedFiatCurrencies.Clear();
        vm.SelectedFiatCurrencies.Add(FiatCurrencyItem.FromCode("EUR"));
        vm.SelectedFiatCurrencies.Add(FiatCurrencyItem.FromCode("GBP"));

        CreateDatabaseViewModel.Response? emittedResponse = null;
        vm.CloseDialog = result => emittedResponse = result as CreateDatabaseViewModel.Response;

        vm.GoNextCommand.Execute(null); // Step 1 -> Step 2
        vm.GoNextCommand.Execute(null); // Step 2 -> Step 3
        vm.GoNextCommand.Execute(null); // Finish

        Assert.That(emittedResponse, Is.Not.Null);
        Assert.That(emittedResponse!.Path, Is.EqualTo("/tmp/my-budget.valt"));
        Assert.That(emittedResponse.Password, Is.EqualTo("secret123"));
        Assert.That(emittedResponse.Language, Is.EqualTo("pt-BR"));
        Assert.That(emittedResponse.SelectedCurrencies, Is.EqualTo(new List<string> { "USD", "EUR", "GBP" }));
    }

    [Test]
    public void GoNext_OnStep3WhenStep1BecomesInvalid_ReturnsToStep1WithoutInvokingCloseDialog()
    {
        var vm = CreateSut();
        PopulateValidStep1(vm);

        var closeDialogCalled = false;
        vm.CloseDialog = _ => closeDialogCalled = true;

        vm.GoNextCommand.Execute(null); // Step 1 -> Step 2
        vm.GoNextCommand.Execute(null); // Step 2 -> Step 3
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Currencies));

        // Defensively invalidate Step 1 while on Step 3
        vm.Password = "short";

        vm.GoNextCommand.Execute(null);

        Assert.That(closeDialogCalled, Is.False);
        Assert.That(vm.CurrentStep, Is.EqualTo(CreateDatabaseStep.Database));
        Assert.That(vm.HasPasswordError, Is.True);
    }

    #endregion

    #region Tri-Locale Resource Parity (SC-5)

    [TestCase("en-US")]
    [TestCase("pt-BR")]
    [TestCase("es")]
    public void AllNewWizardLocalizationKeys_ExistAndAreNonEmptyAcrossAllThreeLocales(string cultureCode)
    {
        var culture = CultureInfo.GetCultureInfo(cultureCode);
        var keys = new[]
        {
            "CreateDatabase_Breadcrumb_Step1",
            "CreateDatabase_Breadcrumb_Step2",
            "CreateDatabase_Breadcrumb_Step3",
            "CreateDatabase_Back",
            "CreateDatabase_Next",
            "CreateDatabase_Finish",
            "CreateDatabase_Step1_Heading",
            "CreateDatabase_Step1_Description",
            "CreateDatabase_Step1_PasswordWarning",
            "CreateDatabase_FilePath_Watermark",
            "CreateDatabase_Validation_PathRequired",
            "CreateDatabase_Validation_PasswordRequired",
            "CreateDatabase_Validation_PasswordMinLength",
            "CreateDatabase_Validation_ConfirmPasswordRequired",
            "CreateDatabase_Validation_PasswordsDoNotMatch",
            "CreateDatabase_Step2_Heading",
            "CreateDatabase_Step2_Description",
            "CreateDatabase_Step2_Hint",
            "CreateDatabase_Step3_Heading",
            "CreateDatabase_Step3_Description"
        };

        foreach (var key in keys)
        {
            var value = language.ResourceManager.GetString(key, culture);
            Assert.That(value, Is.Not.Null.And.Not.Empty, $"Missing or empty resource '{key}' for culture '{cultureCode}'.");
        }
    }

    #endregion
}
