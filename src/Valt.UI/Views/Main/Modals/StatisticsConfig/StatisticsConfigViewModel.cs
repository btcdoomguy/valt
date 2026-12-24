using System.Collections.Generic;
using Valt.App.Kernel.Queries;
using Valt.Infra.Modules.Configuration;

namespace Valt.UI.Views.Main.Modals.StatisticsConfig;

public partial class StatisticsConfigViewModel : CategoryExclusionConfigBaseViewModel
{
    public StatisticsConfigViewModel()
    {
        // Design-time constructor
    }

    public StatisticsConfigViewModel(
        IQueryDispatcher queryDispatcher,
        IConfigurationManager configurationManager)
        : base(queryDispatcher, configurationManager)
    {
    }

    protected override IEnumerable<string> GetExcludedCategoryIds(IConfigurationManager config)
        => config.GetStatisticsExcludedCategoryIds();

    protected override void SaveExcludedCategoryIds(IConfigurationManager config, IEnumerable<string> excludedIds)
        => config.SetStatisticsExcludedCategoryIds(excludedIds);
}
