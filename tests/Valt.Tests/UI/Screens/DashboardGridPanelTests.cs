using System;
using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Valt.UI.Views.Main.Tabs.Reports;

namespace Valt.Tests.UI.Screens;

[TestFixture]
public class DashboardGridPanelTests
{
    [TestCase(0, 1, false)]
    [TestCase(1, 1, false)]
    [TestCase(3, 1, false)]
    [TestCase(4, 2, false)]
    [TestCase(5, 2, false)]
    [TestCase(7, 2, false)]
    [TestCase(8, 3, true)]
    [TestCase(10, 3, true)]
    [TestCase(11, 3, true)]
    [TestCase(12, 4, true)]
    [TestCase(15, 4, true)]
    [TestCase(16, 4, true)]
    public void DashboardData_RowSpan_ShouldBucketNonSeparatorRowCountsIntoFourTiers(
        int rowCount, int expectedRowSpan, bool expectedIsLarge)
    {
        var rows = new ObservableCollection<RowItem>();
        for (var i = 0; i < rowCount; i++)
            rows.Add(new RowItem($"Label {i}", $"Value {i}"));

        var data = new DashboardData("Test Card", rows);

        Assert.Multiple(() =>
        {
            Assert.That(data.RowSpan, Is.EqualTo(expectedRowSpan));
            Assert.That(data.IsLarge, Is.EqualTo(expectedIsLarge));
        });
    }

    [Test]
    public void DashboardData_RowSpan_ShouldIgnoreSeparatorRows()
    {
        var rows = new ObservableCollection<RowItem>();
        for (var i = 0; i < 7; i++)
            rows.Add(new RowItem($"Label {i}", $"Value {i}"));

        for (var i = 0; i < 4; i++)
            rows.Add(RowItem.Separator());

        var data = new DashboardData("Card With Separators", rows);

        Assert.Multiple(() =>
        {
            Assert.That(data.RowSpan, Is.EqualTo(2));
            Assert.That(data.IsLarge, Is.False);
        });
    }

    [Test]
    public void DashboardGridPanel_MixedSpans_ShouldPackWithoutOverlapAndFitDesiredHeights()
    {
        var panel = new DashboardGridPanel
        {
            ItemWidth = 340,
            HorizontalSpacing = 12,
            VerticalSpacing = 12,
            MinColumns = 3
        };

        var span4 = CreateChild(340, 560, rowSpan: 4);
        var span3 = CreateChild(340, 380, rowSpan: 3);
        var span2A = CreateChild(340, 260, rowSpan: 2);
        var span2B = CreateChild(340, 240, rowSpan: 2);
        var span1 = CreateChild(340, 120, rowSpan: 1);

        panel.Children.Add(span4);
        panel.Children.Add(span3);
        panel.Children.Add(span2A);
        panel.Children.Add(span2B);
        panel.Children.Add(span1);

        var available = new Size(340 * 3 + 12 * 2, double.PositiveInfinity);
        panel.Measure(available);
        panel.Arrange(new Rect(panel.DesiredSize));

        Control[] visible = [span4, span3, span2A, span2B, span1];

        Assert.Multiple(() =>
        {
            for (var i = 0; i < visible.Length; i++)
            {
                Assert.That(visible[i].Bounds.Height, Is.GreaterThanOrEqualTo(visible[i].DesiredSize.Height),
                    $"Child {i} was clipped vertically.");

                for (var j = i + 1; j < visible.Length; j++)
                {
                    Assert.That(visible[i].Bounds.Intersects(visible[j].Bounds), Is.False,
                        $"Child {i} ({visible[i].Bounds}) overlaps Child {j} ({visible[j].Bounds}).");
                }
            }

            Assert.That(span3.Bounds.Height, Is.LessThan(span4.Bounds.Height),
                "3-span card should be strictly shorter than 4-span card.");

            // Span-1 card should pack directly beneath the 3-span card in the same column (row 3)
            Assert.That(span1.Bounds.X, Is.EqualTo(span3.Bounds.X).Within(1e-6),
                "1-span card should pack into the 3-span card's column.");
            Assert.That(span1.Bounds.Y, Is.EqualTo(span3.Bounds.Bottom + panel.VerticalSpacing).Within(1e-6),
                "1-span card should start directly below the 3-span card plus vertical spacing.");
        });
    }

    [Test]
    public void DashboardGridPanel_SingleColumnAllFourSpans_ShouldPlaceAllChildrenWithoutOverflow()
    {
        var panel = new DashboardGridPanel
        {
            ItemWidth = 340,
            HorizontalSpacing = 12,
            VerticalSpacing = 12,
            MinColumns = 1
        };

        var children = new FixedSizeControl[5];
        for (var i = 0; i < children.Length; i++)
        {
            children[i] = CreateChild(340, 560, rowSpan: 4);
            panel.Children.Add(children[i]);
        }

        panel.Measure(new Size(340, double.PositiveInfinity));
        panel.Arrange(new Rect(panel.DesiredSize));

        // Each child needs (560 - 3 * 12) / 4 = 131 unit height -> _rowHeight = 141
        // 5 children * 4 spans = 20 unit rows total
        const double expectedRowHeight = (560d - 3 * 12d) / 4d + 10d;
        const double expectedTotalHeight = 20 * expectedRowHeight + 19 * 12d;

        Assert.Multiple(() =>
        {
            Assert.That(panel.DesiredSize.Height, Is.EqualTo(expectedTotalHeight).Within(1e-6));

            for (var i = 0; i < children.Length; i++)
            {
                var expectedY = i * 4 * (expectedRowHeight + 12d);
                Assert.That(children[i].Bounds.X, Is.EqualTo(0d).Within(1e-6));
                Assert.That(children[i].Bounds.Y, Is.EqualTo(expectedY).Within(1e-6));
                Assert.That(children[i].Bounds.Height, Is.GreaterThanOrEqualTo(children[i].DesiredSize.Height));

                for (var j = i + 1; j < children.Length; j++)
                {
                    Assert.That(children[i].Bounds.Intersects(children[j].Bounds), Is.False,
                        $"Child {i} overlaps Child {j}.");
                }
            }
        });
    }

    [Test]
    public void DashboardGridPanel_HiddenChild_ShouldNotOccupyGridRowsOrInflateHeight()
    {
        var panel = new DashboardGridPanel
        {
            ItemWidth = 340,
            HorizontalSpacing = 12,
            VerticalSpacing = 12,
            MinColumns = 3
        };

        var hiddenTall = CreateChild(340, 800, rowSpan: 4);
        hiddenTall.IsVisible = false;

        var visibleA = CreateChild(340, 100, rowSpan: 1);
        var visibleB = CreateChild(340, 100, rowSpan: 1);

        panel.Children.Add(hiddenTall);
        panel.Children.Add(visibleA);
        panel.Children.Add(visibleB);

        var available = new Size(340 * 3 + 12 * 2, double.PositiveInfinity);
        panel.Measure(available);
        panel.Arrange(new Rect(panel.DesiredSize));

        // Only the two visible 1-span children (height 100 -> _rowHeight = 110) occupy row 0
        const double expectedHeight = 100d + 10d;

        Assert.Multiple(() =>
        {
            Assert.That(panel.DesiredSize.Height, Is.EqualTo(expectedHeight).Within(1e-6));
            Assert.That(visibleA.Bounds.Y, Is.EqualTo(0d).Within(1e-6));
            Assert.That(visibleB.Bounds.Y, Is.EqualTo(0d).Within(1e-6));
            Assert.That(visibleA.Bounds.X, Is.EqualTo(0d).Within(1e-6));
            Assert.That(visibleB.Bounds.X, Is.EqualTo(340d + 12d).Within(1e-6));
        });
    }

    [Test]
    public void DashboardData_FooterNote_ShouldDefaultToNullAndComputeHasFooterNote()
    {
        var rows = new ObservableCollection<RowItem>
        {
            new("Label 1", "Value 1"),
            new("Label 2", "Value 2")
        };

        var defaultData = new DashboardData("Title", rows);
        var whitespaceData = new DashboardData("Title", rows, FooterNote: "   ");
        var footerData = new DashboardData("Title", rows, FooterNote: "* based on prices from last day");

        Assert.Multiple(() =>
        {
            Assert.That(defaultData.FooterNote, Is.Null);
            Assert.That(defaultData.HasFooterNote, Is.False);
            Assert.That(whitespaceData.HasFooterNote, Is.False);
            Assert.That(footerData.FooterNote, Is.EqualTo("* based on prices from last day"));
            Assert.That(footerData.HasFooterNote, Is.True);
            Assert.That(footerData.RowSpan, Is.EqualTo(defaultData.RowSpan));
        });
    }

    [Test]
    public void DashboardGridPanel_FooterBearingCard_ShouldAccommodateTallerDesiredHeight()
    {
        var panel = new DashboardGridPanel
        {
            ItemWidth = 340,
            HorizontalSpacing = 12,
            VerticalSpacing = 12,
            MinColumns = 3
        };

        // Simulate a 3-span card with extra height from a footer disclaimer
        var footerSpan3 = CreateChild(340, 420, rowSpan: 3);
        var regularSpan3 = CreateChild(340, 380, rowSpan: 3);
        var span1 = CreateChild(340, 120, rowSpan: 1);

        panel.Children.Add(footerSpan3);
        panel.Children.Add(regularSpan3);
        panel.Children.Add(span1);

        var available = new Size(340 * 3 + 12 * 2, double.PositiveInfinity);
        panel.Measure(available);
        panel.Arrange(new Rect(panel.DesiredSize));

        // footerSpan3 drives _rowHeight = (420 - 2 * 12) / 3 + 10 = 142
        const double expectedRowHeight = (420d - 2 * 12d) / 3d + 10d;
        const double expectedTotalHeight = 3 * expectedRowHeight + 2 * 12d;

        Assert.Multiple(() =>
        {
            Assert.That(panel.DesiredSize.Height, Is.EqualTo(expectedTotalHeight).Within(1e-6));
            Assert.That(footerSpan3.Bounds.Height, Is.GreaterThanOrEqualTo(420d));
            Assert.That(regularSpan3.Bounds.Height, Is.GreaterThanOrEqualTo(380d));
            Assert.That(span1.Bounds.Height, Is.GreaterThanOrEqualTo(120d));
            Assert.That(footerSpan3.Bounds.Intersects(regularSpan3.Bounds), Is.False);
            Assert.That(footerSpan3.Bounds.Intersects(span1.Bounds), Is.False);
            Assert.That(regularSpan3.Bounds.Intersects(span1.Bounds), Is.False);
        });
    }

    private static FixedSizeControl CreateChild(double width, double height, int rowSpan)
    {
        var control = new FixedSizeControl(new Size(width, height));
        DashboardGridPanel.SetRowSpan(control, rowSpan);
        return control;
    }

    private sealed class FixedSizeControl(Size desiredSize) : Control
    {
        protected override Size MeasureOverride(Size availableSize) => desiredSize;
    }
}
