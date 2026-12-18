namespace CmuExplore.Domain.Common;

/// <summary>A domain rule was broken (e.g. a required field is empty). Maps to 422.</summary>
public class DomainException(string message) : Exception(message);
