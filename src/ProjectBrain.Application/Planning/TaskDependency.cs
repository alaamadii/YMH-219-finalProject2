namespace ProjectBrain.Application.Planning;

public sealed record TaskDependency(Guid TaskId, Guid PrerequisiteId);
