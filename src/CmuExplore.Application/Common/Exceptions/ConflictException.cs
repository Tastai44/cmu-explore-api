namespace CmuExplore.Application.Common.Exceptions;

/// <summary>The request clashes with existing data (e.g. a client-supplied id that is already used). Maps to 409.</summary>
public sealed class ConflictException(string message) : Exception(message);
