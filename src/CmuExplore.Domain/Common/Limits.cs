namespace CmuExplore.Domain.Common;

/// <summary>Column lengths. Generous on purpose: the frontend sets few limits, and validators can be stricter.</summary>
public static class Limits
{
    public const int Email = 320;
    public const int Name = 100;
    public const int ShortText = 100;
    public const int FileName = 255;
    public const int Title = 200;
    public const int Location = 300;
    public const int Emoji = 64;
    public const int LongText = 10_000;
    /// <summary>Post share status (Public, Friend, Group, Private) and notification status: copied frontend strings.</summary>
    public const int Status = 32;
}
