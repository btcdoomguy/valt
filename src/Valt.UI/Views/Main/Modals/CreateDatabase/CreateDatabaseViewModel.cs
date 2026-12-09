using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Valt.UI.Base;
using Valt.UI.Helpers;
using Valt.UI.Lang;
using Valt.UI.Services.LocalStorage;

namespace Valt.UI.Views.Main.Modals.CreateDatabase;

public enum CreateDatabaseStep
{
    Database = 0,
    Language = 1,
    Currencies = 2
}

public partial class CreateDatabaseViewModel : ValtModalValidatorViewModel
{
    public CreateDatabaseViewModel(ILocalStorageService? localStorageService = null)
    {
        _selectedLanguage = ResolveDefaultLanguage(localStorageService?.LoadCulture());
    }

    #region Wizard State

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStep1))]
    [NotifyPropertyChangedFor(nameof(IsStep2))]
    [NotifyPropertyChangedFor(nameof(IsStep3))]
    [NotifyPropertyChangedFor(nameof(IsStep1Completed))]
    [NotifyPropertyChangedFor(nameof(IsStep2Completed))]
    [NotifyPropertyChangedFor(nameof(CanGoBack))]
    [NotifyPropertyChangedFor(nameof(IsFinalStep))]
    [NotifyPropertyChangedFor(nameof(NextButtonText))]
    [NotifyPropertyChangedFor(nameof(NextButtonIcon))]
    private CreateDatabaseStep _currentStep = CreateDatabaseStep.Database;

    public bool IsStep1 => CurrentStep == CreateDatabaseStep.Database;
    public bool IsStep2 => CurrentStep == CreateDatabaseStep.Language;
    public bool IsStep3 => CurrentStep == CreateDatabaseStep.Currencies;
    public bool IsStep1Completed => CurrentStep > CreateDatabaseStep.Database;
    public bool IsStep2Completed => CurrentStep > CreateDatabaseStep.Language;
    public bool CanGoBack => CurrentStep > CreateDatabaseStep.Database;
    public bool IsFinalStep => CurrentStep == CreateDatabaseStep.Currencies;
    public string NextButtonText => IsFinalStep ? language.CreateDatabase_Finish : language.CreateDatabase_Next;
    public string NextButtonIcon => IsFinalStep ? "\uE5CA" : "\uE5C8";

    #endregion

    #region Form Data

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(
        ErrorMessageResourceType = typeof(language),
        ErrorMessageResourceName = nameof(language.CreateDatabase_Validation_PathRequired))]
    private string _path = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(
        ErrorMessageResourceType = typeof(language),
        ErrorMessageResourceName = nameof(language.CreateDatabase_Validation_PasswordRequired))]
    [MinLength(6,
        ErrorMessageResourceType = typeof(language),
        ErrorMessageResourceName = nameof(language.CreateDatabase_Validation_PasswordMinLength))]
    private string _password = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(
        ErrorMessageResourceType = typeof(language),
        ErrorMessageResourceName = nameof(language.CreateDatabase_Validation_ConfirmPasswordRequired))]
    [CustomValidation(typeof(CreateDatabaseViewModel), nameof(ValidatePassword))]
    private string _confirmPassword = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPathError))]
    private string? _pathError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPasswordError))]
    private string? _passwordError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConfirmPasswordError))]
    private string? _confirmPasswordError;

    public bool HasPathError => !string.IsNullOrEmpty(PathError);
    public bool HasPasswordError => !string.IsNullOrEmpty(PasswordError);
    public bool HasConfirmPasswordError => !string.IsNullOrEmpty(ConfirmPasswordError);

    [ObservableProperty]
    private string _selectedLanguage;

    /// <summary>
    /// All available fiat currencies (excluding USD which is mandatory)
    /// </summary>
    public AvaloniaList<FiatCurrencyItem> AvailableFiatCurrencies { get; } = new(FiatCurrencyItem.GetAllExceptUsd());

    /// <summary>
    /// Selected fiat currencies (excluding USD which is mandatory)
    /// </summary>
    public AvaloniaList<FiatCurrencyItem> SelectedFiatCurrencies { get; } = new(GetDefaultSelectedCurrencies());

    #endregion

    public static List<ComboBoxValue> AvailableLanguages =>
    [
        new("English (en-US)", "en-US"),
        new("Español (es)", "es"),
        new("Português (pt-BR)", "pt-BR"),
    ];

    private static List<FiatCurrencyItem> GetDefaultSelectedCurrencies()
    {
        return new List<FiatCurrencyItem>
        {
            FiatCurrencyItem.FromCode("BRL"),
            FiatCurrencyItem.FromCode("EUR"),
        };
    }

    internal static string ResolveDefaultLanguage(string? appCulture = null)
    {
        var candidate = !string.IsNullOrWhiteSpace(appCulture)
            ? appCulture
            : !string.IsNullOrWhiteSpace(language.Culture?.Name)
                ? language.Culture.Name
                : !string.IsNullOrWhiteSpace(CultureInfo.CurrentUICulture.Name)
                    ? CultureInfo.CurrentUICulture.Name
                    : CultureInfo.CurrentCulture.Name;

        if (candidate.StartsWith("pt", StringComparison.OrdinalIgnoreCase))
            return "pt-BR";
        if (candidate.StartsWith("es", StringComparison.OrdinalIgnoreCase))
            return "es";
        return "en-US";
    }

    partial void OnPathChanged(string value)
    {
        RefreshStep1InlineErrors();
    }

    partial void OnPasswordChanged(string value)
    {
        if (!string.IsNullOrEmpty(ConfirmPassword) || GetErrors(nameof(ConfirmPassword)).Any())
        {
            ValidateProperty(ConfirmPassword, nameof(ConfirmPassword));
        }

        RefreshStep1InlineErrors();
    }

    partial void OnConfirmPasswordChanged(string value)
    {
        RefreshStep1InlineErrors();
    }

    private void RefreshStep1InlineErrors()
    {
        PathError = GetErrors(nameof(Path)).FirstOrDefault()?.ErrorMessage;
        PasswordError = GetErrors(nameof(Password)).FirstOrDefault()?.ErrorMessage;
        ConfirmPasswordError = GetErrors(nameof(ConfirmPassword)).FirstOrDefault()?.ErrorMessage;
    }

    private bool ValidateStep1()
    {
        ValidateProperty(Path, nameof(Path));
        ValidateProperty(Password, nameof(Password));
        ValidateProperty(ConfirmPassword, nameof(ConfirmPassword));
        RefreshStep1InlineErrors();

        return !GetErrors(nameof(Path)).Any()
            && !GetErrors(nameof(Password)).Any()
            && !GetErrors(nameof(ConfirmPassword)).Any();
    }

    [RelayCommand]
    private void GoNext()
    {
        switch (CurrentStep)
        {
            case CreateDatabaseStep.Database:
                if (ValidateStep1())
                {
                    CurrentStep = CreateDatabaseStep.Language;
                }
                break;

            case CreateDatabaseStep.Language:
                CurrentStep = CreateDatabaseStep.Currencies;
                break;

            case CreateDatabaseStep.Currencies:
                if (!ValidateStep1())
                {
                    CurrentStep = CreateDatabaseStep.Database;
                    return;
                }

                // Build the list of selected currencies (always include USD)
                var selectedCurrencies = new List<string> { "USD" };
                selectedCurrencies.AddRange(SelectedFiatCurrencies.Select(c => c.Code));

                CloseDialog?.Invoke(new Response(Path, Password, SelectedLanguage, selectedCurrencies));
                break;
        }
    }

    [RelayCommand]
    private void GoBack()
    {
        if (CanGoBack)
        {
            CurrentStep = (CreateDatabaseStep)((int)CurrentStep - 1);
        }
    }

    [RelayCommand]
    private void GoToStep(CreateDatabaseStep targetStep)
    {
        if (targetStep < CurrentStep)
        {
            CurrentStep = targetStep;
        }
    }

    [RelayCommand]
    private void Ok() => GoNext();

    [RelayCommand]
    private void Cancel()
    {
        CloseWindow?.Invoke();
    }

    [RelayCommand]
    private Task CloseEmpty()
    {
        CloseWindow?.Invoke();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SaveDatabaseFile()
    {
        var fileResult = await OwnerWindow!.StorageProvider.SaveFilePickerAsync(CreateFilePickerSaveOptions());

        var pathResponse = fileResult?.Path.LocalPath;

        if (pathResponse is not null)
        {
            Path = pathResponse;
        }
    }

    public static ValidationResult? ValidatePassword(string? confirmPassword, ValidationContext context)
    {
        var instance = (CreateDatabaseViewModel)context.ObjectInstance;
        var isValid = instance.Password == instance.ConfirmPassword;

        return isValid
            ? ValidationResult.Success
            : new ValidationResult(language.CreateDatabase_Validation_PasswordsDoNotMatch);
    }

    private static FilePickerSaveOptions CreateFilePickerSaveOptions()
    {
        return new FilePickerSaveOptions()
        {
            Title = language.CreateDatabaseTitle,
            DefaultExtension = "valt",
            SuggestedFileName = "MyDatabase.valt",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("VALT Files")
                {
                    Patterns = new[] { "*.valt" }
                },
                new FilePickerFileType("All Files")
                {
                    Patterns = new[] { "*" }
                }
            }
        };
    }

    public record Response(string Path, string Password, string Language, List<string> SelectedCurrencies);
}
