using Valt.App.Kernel.Commands;

namespace Valt.App.Modules.Goals.Commands.MaterializeRecurringGoals;

public record MaterializeRecurringGoalsCommand : ICommand<MaterializeRecurringGoalsResult>
{
    public DateOnly? Today { get; init; }
}

public record MaterializeRecurringGoalsResult(int MaterializedCount);
