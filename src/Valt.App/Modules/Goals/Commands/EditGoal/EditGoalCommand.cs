using Valt.App.Kernel.Commands;
using Valt.App.Modules.Goals.DTOs;

namespace Valt.App.Modules.Goals.Commands.EditGoal;

public record EditGoalCommand : ICommand<EditGoalResult>
{
    public required string GoalId { get; init; }

    /// <summary>
    /// Reference date for the goal period.
    /// </summary>
    public required DateOnly RefDate { get; init; }

    /// <summary>
    /// Period type: 0=Monthly, 1=Yearly
    /// </summary>
    public required int Period { get; init; }

    /// <summary>
    /// Start date for the goal period. Only used for Yearly goals.
    /// </summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>
    /// The goal type configuration.
    /// </summary>
    public required GoalTypeInputDTO GoalType { get; init; }

    /// <summary>
    /// Whether this goal auto-repeats for future periods.
    /// </summary>
    public bool IsRecurring { get; init; } = false;
}

public record EditGoalResult;
