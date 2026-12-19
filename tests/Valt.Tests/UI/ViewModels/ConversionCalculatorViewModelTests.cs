using System;
using System.Globalization;
using Valt.UI.Views.Main.Modals.ConversionCalculator;

namespace Valt.Tests.UI.ViewModels;

[TestFixture]
public class ConversionCalculatorViewModelTests
{
    private CultureInfo _originalUiCulture = null!;

    [SetUp]
    public void SetUp()
    {
        _originalUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
    }

    [TearDown]
    public void TearDown()
    {
        CultureInfo.CurrentUICulture = _originalUiCulture;
    }

    [TestCase("69.42", "69.42")]
    [TestCase("69.42 + 65.30", "134.72")]
    [TestCase("0.1 + 0.2", "0.3")]
    [TestCase("2 + 3 * 4", "14")]
    [TestCase("(2 + 3) * 4", "20")]
    [TestCase("-69.42 + 65.30", "-4.12")]
    [TestCase("-(2 + 3)", "-5")]
    [TestCase("10 / 4", "2.5")]
    [TestCase("65.", "65")]
    [TestCase("0.", "0")]
    [TestCase("69.42 + 65.", "134.42")]
    [TestCase(".5", "0.5")]
    public void EvaluateDecimalExpression_ValidExpressions_ReturnsExactDecimal(string expression, string expected)
    {
        var result = ConversionCalculatorViewModel.EvaluateDecimalExpression(expression);

        Assert.That(result, Is.EqualTo(decimal.Parse(expected, CultureInfo.InvariantCulture)));
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(".")]
    [TestCase("69.42 + .")]
    [TestCase("69.42 + ")]
    [TestCase("(1 + 2")]
    [TestCase("1.2.3")]
    [TestCase("1 2")]
    public void EvaluateDecimalExpression_InvalidExpressions_ThrowsFormatException(string expression)
    {
        Assert.Throws<FormatException>(() => ConversionCalculatorViewModel.EvaluateDecimalExpression(expression));
    }

    [Test]
    public void EvaluateDecimalExpression_DivisionByZero_ThrowsDivideByZeroException()
    {
        Assert.Throws<DivideByZeroException>(() => ConversionCalculatorViewModel.EvaluateDecimalExpression("10 / 0"));
    }

    [Test]
    public void Expression_FloatingPointTrapAddition_SetsExactCalculatedAndDisplayValue()
    {
        var vm = new ConversionCalculatorViewModel();

        vm.Expression = "69.42 + 65.30";

        Assert.Multiple(() =>
        {
            Assert.That(vm.CalculatedValue, Is.EqualTo(134.72m));
            Assert.That(vm.DisplayValue, Is.EqualTo("134.72"));
            Assert.That(vm.OkCommand.CanExecute(null), Is.True);
        });
    }

    [Test]
    public void Expression_DisplayOperators_EvaluateCorrectly()
    {
        var vm = new ConversionCalculatorViewModel();

        vm.Expression = "2 + 3 × 4";
        Assert.That(vm.CalculatedValue, Is.EqualTo(14m));

        vm.Expression = "10 ÷ 4";
        Assert.That(vm.CalculatedValue, Is.EqualTo(2.5m));
    }

    [Test]
    public void IncrementalInput_WithTrailingDecimalPoint_RemainsValidAndUpdatesOnSubsequentDigits()
    {
        var vm = new ConversionCalculatorViewModel();

        foreach (var ch in new[] { "6", "9" })
        {
            vm.AppendCharacterCommand.Execute(ch);
        }
        vm.AppendDecimalCommand.Execute(null);
        foreach (var ch in new[] { "4", "2", " ", "+", " ", "6", "5" })
        {
            vm.AppendCharacterCommand.Execute(ch);
        }
        vm.AppendDecimalCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(vm.Expression, Is.EqualTo("69.42 + 65."));
            Assert.That(vm.CalculatedValue, Is.EqualTo(134.42m));
            Assert.That(vm.DisplayValue, Is.EqualTo("134.42"));
            Assert.That(vm.OkCommand.CanExecute(null), Is.True);
        });

        vm.AppendCharacterCommand.Execute("3");
        vm.AppendCharacterCommand.Execute("0");

        Assert.Multiple(() =>
        {
            Assert.That(vm.Expression, Is.EqualTo("69.42 + 65.30"));
            Assert.That(vm.CalculatedValue, Is.EqualTo(134.72m));
            Assert.That(vm.DisplayValue, Is.EqualTo("134.72"));
            Assert.That(vm.OkCommand.CanExecute(null), Is.True);
        });
    }

    [Test]
    public void Expression_PortugueseBrazilCulture_EvaluatesCommaDecimalAndTrailingComma()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
        var vm = new ConversionCalculatorViewModel();

        vm.Expression = "69,42 + 65,";

        Assert.Multiple(() =>
        {
            Assert.That(vm.DecimalSeparator, Is.EqualTo(","));
            Assert.That(vm.CalculatedValue, Is.EqualTo(134.42m));
            Assert.That(vm.DisplayValue, Is.EqualTo("134,42"));
            Assert.That(vm.OkCommand.CanExecute(null), Is.True);
        });
    }

    [TestCase("69.42 + ")]
    [TestCase(".")]
    [TestCase("")]
    public void Expression_IncompleteOrInvalid_ClearsCalculatedAndDisplayValue(string expression)
    {
        var vm = new ConversionCalculatorViewModel();
        vm.Expression = "10";

        vm.Expression = expression;

        Assert.Multiple(() =>
        {
            Assert.That(vm.CalculatedValue, Is.Null);
            Assert.That(vm.DisplayValue, Is.EqualTo(string.Empty));
            Assert.That(vm.OkCommand.CanExecute(null), Is.False);
        });
    }
}
