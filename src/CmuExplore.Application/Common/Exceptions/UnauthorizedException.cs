namespace CmuExplore.Application.Common.Exceptions;

/// <summary>The request isn't signed in (or its token doesn't identify a user). Maps to 401.</summary>
public sealed class UnauthorizedException(string message) : Exception(message);
