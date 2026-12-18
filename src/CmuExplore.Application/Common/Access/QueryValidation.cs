using FluentValidation;
using FluentValidation.Results;

namespace CmuExplore.Application.Common.Access;

public static class QueryValidation
{
    /// <summary>A 400 naming the query parameter, as validators do for request bodies.</summary>
    public static ValidationException Invalid(string parameter, string message) => new([new ValidationFailure(parameter, message)]);

    /// <summary>Splits list parameters sent either as <c>uids=a,b</c> or as <c>uids=a&amp;uids=b</c>.</summary>
    public static IReadOnlyList<string> SplitList(IEnumerable<string>? values) =>
        (values ?? []).SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct().ToList();
}
