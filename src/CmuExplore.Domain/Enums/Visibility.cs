namespace CmuExplore.Domain.Enums;

/// <summary>Who can see a post or event. Stored and sent by name, as the frontend does.</summary>
public enum Visibility
{
    Public,
    /// <summary>Friends only.</summary>
    Friend,
    Private,
}
