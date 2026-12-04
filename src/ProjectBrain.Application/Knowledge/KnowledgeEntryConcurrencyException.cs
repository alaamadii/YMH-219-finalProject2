namespace ProjectBrain.Application.Knowledge;

public sealed class KnowledgeEntryConcurrencyException(string message) : InvalidOperationException(message);
