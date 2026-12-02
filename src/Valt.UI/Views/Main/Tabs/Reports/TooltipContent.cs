using System.Collections.Generic;

namespace Valt.UI.Views.Main.Tabs.Reports;

public sealed record TooltipContent(IReadOnlyList<TooltipLine> Lines)
{
    public static TooltipContent Text(string text) =>
        new([new TooltipLine([new TooltipRun(text)])]);
}

public sealed record TooltipLine(IReadOnlyList<TooltipRun> Runs);

public sealed record TooltipRun(string Text, bool Bold = false);
