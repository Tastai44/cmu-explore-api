namespace CmuExplore.Domain.Common;

internal static class Guard
{
    public static string Id(string? value, string fieldName)
    {
        if (!EntityId.IsValid(value))
            throw new DomainException(
                $"{fieldName} must be 1-{EntityId.MaxLength} characters of letters, digits, '-' or '_'.");
        return value!;
    }

    public static string? OptionalId(string? value, string fieldName) =>
        string.IsNullOrEmpty(value) ? null : Id(value, fieldName);

    /// <summary>Required, non-blank text, trimmed.</summary>
    public static string Required(string? value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{fieldName} is required.");
        return Length(value.Trim(), fieldName, maxLength);
    }

    /// <summary>Text that may be empty (the frontend stores "" rather than null), trimmed; null becomes "".</summary>
    public static string Text(string? value, string fieldName, int maxLength) =>
        Length(value?.Trim() ?? "", fieldName, maxLength);

    /// <summary>Optional text: blank becomes null.</summary>
    public static string? Optional(string? value, string fieldName, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : Length(value.Trim(), fieldName, maxLength);

    public static string Email(string? value)
    {
        var email = Required(value, "Email", Limits.Email).ToLowerInvariant();
        var at = email.IndexOf('@');
        if (at <= 0 || at == email.Length - 1)
            throw new DomainException("Email must be a valid email address.");
        return email;
    }

    public static TEnum DefinedEnum<TEnum>(TEnum value, string fieldName) where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new DomainException($"{fieldName} has an invalid value '{value}'.");
        return value;
    }

    /// <summary>Local times are converted to UTC; unspecified ones are taken to be UTC already.</summary>
    public static DateTime Utc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };

    public static string[] FileNames(IEnumerable<string>? names, string fieldName) =>
        (names ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => Length(n.Trim(), fieldName, Limits.FileName)).ToArray();

    private static string Length(string value, string fieldName, int maxLength) =>
        value.Length > maxLength ? throw new DomainException($"{fieldName} must be {maxLength} characters or fewer.") : value;
}
