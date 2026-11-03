namespace ProjectBrain.Application.Projects;

/// <summary>Caller must reload and reconcile the project before retrying a stale write.</summary>
public sealed class ProjectConcurrencyException(string message) : Exception(message);
