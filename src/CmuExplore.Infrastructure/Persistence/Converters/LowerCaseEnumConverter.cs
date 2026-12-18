using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CmuExplore.Infrastructure.Persistence.Converters;

/// <summary>Stores an enum as its lower-case name ("admin", "direct"), the values the frontend and plan use.</summary>
public sealed class LowerCaseEnumConverter<TEnum>() : ValueConverter<TEnum, string>(
    v => v.ToString().ToLowerInvariant(),
    v => Enum.Parse<TEnum>(v, true))
    where TEnum : struct, Enum
{
    public static IEnumerable<string> Names => Enum.GetNames<TEnum>().Select(n => n.ToLowerInvariant());
}
