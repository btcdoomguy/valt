using Valt.App.Kernel;
using Valt.App.Kernel.Commands;
using Valt.Core.Modules.Goals;
using Valt.Core.Modules.Goals.Contracts;

namespace Valt.App.Modules.Goals.Commands.SetGoalRecurrence;

internal sealed class SetGoalRecurrenceHandler : ICommandHandler<SetGoalRecurrenceCommand, SetGoalRecurrenceResult>
{
    private readonly IGoalRepository _goalRepository;

    public SetGoalRecurrenceHandler(IGoalRepository goalRepository)
    {
        _goalRepository = goalRepository;
    }

    public async Task<Result<SetGoalRecurrenceResult>> HandleAsync(
        SetGoalRecurrenceCommand command,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.GoalId))
            return Result<SetGoalRecurrenceResult>.Failure(
                new Error("VALIDATION_FAILED", "Validation failed", new Dictionary<string, string[]>
                {
                    { nameof(command.GoalId), ["Goal ID is required"] }
                }));

        if (command.GoalId.Length != 24 || !command.GoalId.All(Uri.IsHexDigit))
            return Result<SetGoalRecurrenceResult>.Failure(
                new Error("VALIDATION_FAILED", "Validation failed", new Dictionary<string, string[]>
                {
                    { nameof(command.GoalId), ["Goal ID must be a valid 24-character hex identifier"] }
                }));

        var goal = await _goalRepository.GetByIdAsync(new GoalId(command.GoalId));

        if (goal is null)
            return Result<SetGoalRecurrenceResult>.Failure(
                "GOAL_NOT_FOUND", $"Goal with id {command.GoalId} not found");

        goal.SetRecurring(command.IsRecurring);
        await _goalRepository.SaveAsync(goal);

        return Result<SetGoalRecurrenceResult>.Success(new SetGoalRecurrenceResult());
    }
}
