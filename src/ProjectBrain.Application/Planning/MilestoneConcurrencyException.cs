namespace ProjectBrain.Application.Planning;

public sealed class MilestoneConcurrencyException(string message) : InvalidOperationException(message);
