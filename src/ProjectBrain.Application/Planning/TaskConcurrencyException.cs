namespace ProjectBrain.Application.Planning;

public sealed class TaskConcurrencyException(string message) : InvalidOperationException(message);
