namespace CmuExplore.Application.Common.Exceptions;

/// <summary>The requested record doesn't exist (or the caller may not know it exists). Maps to 404.</summary>
public sealed class NotFoundException(string resource, object id)
    : Exception($"{resource} '{id}' was not found.");
