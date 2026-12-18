using System.Reflection;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace CmuExplore.API.Authentication;

/// <summary>Marks a controller that exists only when ASPNETCORE_ENVIRONMENT=Development.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class DevelopmentOnlyAttribute : Attribute;

/// <summary>Leaves <see cref="DevelopmentOnlyAttribute"/> controllers out of every other environment: their routes 404.</summary>
public sealed class DevelopmentOnlyControllerFeatureProvider(IWebHostEnvironment environment) : ControllerFeatureProvider
{
    protected override bool IsController(TypeInfo typeInfo) =>
        base.IsController(typeInfo) &&
        (environment.IsDevelopment() || typeInfo.GetCustomAttribute<DevelopmentOnlyAttribute>() is null);
}
