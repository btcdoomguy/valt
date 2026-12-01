using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace Valt.UI.Views.Main.Tabs.Transactions.Models;

public static class FixedExpenseListResources
{
    private static SolidColorBrush? _defaultForegroundResource;
    private static SolidColorBrush? _paidForegroundResource;
    private static SolidColorBrush? _ignoredForegroundResource;
    private static SolidColorBrush? _lateForegroundResource;
    private static SolidColorBrush? _warningForegroundResource;

    private static SolidColorBrush? _defaultDayBorderResource;
    private static SolidColorBrush? _ignoredDayBorderResource;
    private static SolidColorBrush? _lateDayBorderResource;
    private static SolidColorBrush? _warningDayBorderResource;


    public static void Initialize()
    {
        _defaultForegroundResource = GetResource("Text100Brush", Colors.Gray);
        _ignoredForegroundResource = GetResource("Text500Brush", Colors.Gray);
        _paidForegroundResource = GetResource("SemanticPositive500Brush", Colors.Gray);
        _lateForegroundResource = GetResource("SemanticNegative200Brush", Colors.Gray);
        _warningForegroundResource = GetResource("SemanticWarning400Brush", Colors.Yellow);

        _defaultDayBorderResource = GetResource("Text400Brush", Colors.DarkGray);
        _ignoredDayBorderResource = GetResource("Text700Brush", Colors.DimGray);
        _lateDayBorderResource = GetResource("SemanticNegative500Brush", Colors.DarkRed);
        _warningDayBorderResource = GetResource("SemanticWarning700Brush", Colors.DarkGoldenrod);
    }

    private static SolidColorBrush GetResource(string key, Color defaultColor)
    {
        if (!Application.Current!.TryGetResource(key, ThemeVariant.Default, out var resource))
        {
            return new SolidColorBrush(defaultColor);
        }

        return (SolidColorBrush)resource!;
    }

    public static SolidColorBrush DefaultForeground
    {
        get
        {
            if (_defaultForegroundResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _defaultForegroundResource;
        }
    }

    public static SolidColorBrush PaidForeground
    {
        get
        {
            if (_paidForegroundResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _paidForegroundResource;
        }
    }
    
    public static SolidColorBrush IgnoredForeground
    {
        get
        {
            if (_ignoredForegroundResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _ignoredForegroundResource;
        }
    }
    
    public static SolidColorBrush LateForeground
    {
        get
        {
            if (_lateForegroundResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _lateForegroundResource;
        }
    }

    public static SolidColorBrush WarningForeground
    {
        get
        {
            if (_warningForegroundResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _warningForegroundResource;
        }
    }

    public static SolidColorBrush DefaultDayBorder
    {
        get
        {
            if (_defaultDayBorderResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _defaultDayBorderResource;
        }
    }

    public static SolidColorBrush IgnoredDayBorder
    {
        get
        {
            if (_ignoredDayBorderResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _ignoredDayBorderResource;
        }
    }

    public static SolidColorBrush LateDayBorder
    {
        get
        {
            if (_lateDayBorderResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _lateDayBorderResource;
        }
    }

    public static SolidColorBrush WarningDayBorder
    {
        get
        {
            if (_warningDayBorderResource is null)
            {
                throw new InvalidOperationException("Resources not initialized. Call Initialize() first.");
            }
            return _warningDayBorderResource;
        }
    }
}