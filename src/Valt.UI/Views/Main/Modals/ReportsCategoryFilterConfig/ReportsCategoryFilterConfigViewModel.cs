using System.Collections.Generic;
using Valt.App.Kernel.Queries;
using Valt.Infra.Modules.Configuration;

namespace Valt.UI.Views.Main.Modals.ReportsCategoryFilterConfig;

public partial class ReportsCategoryFilterConfigViewModel : CategoryExclusionConfigBaseViewModel
{
    public ReportsCategoryFilterConfigViewModel()
    {
        // Design-time constructor
    }

    public ReportsCategoryFilterConfigViewModel(
        IQueryDispatcher queryDispatcher,
        IConfigurationManager configurationManager)
        : base(queryDispatcher, configurationManager)
    {
    }

    protected override IEnumerable<string> GetExcludedCategoryIds(IConfigurationManager config)
        => config.GetReportsAnalyticsCategoryFilterExcludedIds();

    protected override void SaveExcludedCategoryIds(IConfigurationManager config, IEnumerable<string> excludedIds)
        => config.SetReportsAnalyticsCategoryFilterExcludedIds(excludedIds);
}
