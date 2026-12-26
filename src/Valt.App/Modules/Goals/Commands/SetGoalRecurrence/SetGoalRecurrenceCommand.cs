using Valt.App.Kernel.Commands;

namespace Valt.App.Modules.Goals.Commands.SetGoalRecurrence;

public record SetGoalRecurrenceCommand : ICommand<SetGoalRecurrenceResult>
{
    public required string GoalId { get; init; }
    public required bool IsRecurring { get; init; }
}

public record SetGoalRecurrenceResult;
