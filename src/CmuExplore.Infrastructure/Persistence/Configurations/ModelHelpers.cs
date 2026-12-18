using CmuExplore.Domain.Common;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CmuExplore.Infrastructure.Persistence.Configurations;

internal static class ModelHelpers
{
    public const int EnumMaxLength = 32;

    /// <summary>Enums are stored as readable strings; check constraints keep the column to known names.</summary>
    public static string EnumCheck(string column, IEnumerable<string> names) =>
        $"{column} IN ({string.Join(", ", names.Select(n => $"'{n}'"))})";

    public static string EnumCheck<TEnum>(string column) where TEnum : struct, Enum =>
        EnumCheck(column, Enum.GetNames<TEnum>());

    /// <summary>A string id column. Ids come from the client or <see cref="EntityId.New"/>, never from the database.</summary>
    public static PropertyBuilder<string> IsId(this PropertyBuilder<string> property) =>
        property.HasMaxLength(EntityId.MaxLength).ValueGeneratedNever();
}
