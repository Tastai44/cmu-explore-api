namespace CmuExplore.Application.Common.Exceptions;

/// <summary>The caller is signed in but may not do this (e.g. edit someone else's post). Maps to 403.</summary>
public sealed class ForbiddenException(string message) : Exception(message);
