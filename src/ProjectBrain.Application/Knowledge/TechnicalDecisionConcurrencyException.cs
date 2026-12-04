namespace ProjectBrain.Application.Knowledge;

public sealed class TechnicalDecisionConcurrencyException(string message) : InvalidOperationException(message);
