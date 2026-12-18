using System.Text.Json.Serialization;
using CmuExplore.API.Authentication;
using CmuExplore.API.Cli;
using CmuExplore.API.Infrastructure;
using CmuExplore.Application;
using CmuExplore.Infrastructure;
using CmuExplore.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers(options => options.Filters.Add(new ProblemJsonResultFilter()))
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        // Optional fields in the frontend interfaces (updateAt?, groupId? …) are left out rather than sent as null.
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    })
    .ConfigureApplicationPartManager(parts =>
    {
        // Development-only controllers (POST /api/dev/token) don't exist in any other environment.
        var defaultProvider = parts.FeatureProviders.OfType<Microsoft.AspNetCore.Mvc.Controllers.ControllerFeatureProvider>().ToList();
        foreach (var provider in defaultProvider)
            parts.FeatureProviders.Remove(provider);
        parts.FeatureProviders.Add(new DevelopmentOnlyControllerFeatureProvider(builder.Environment));
    });
// The OpenAPI document generator reads these options, so enums are documented as strings too.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddOperationTransformer<BearerSecurityRequirementTransformer>();
});
builder.Services.AddFrontendCors(builder.Configuration);
builder.Services.AddCmuExploreAuthentication(builder.Configuration, builder.Environment);

builder.Services.AddApplication();
// Live updates (phase 7): registered before AddInfrastructure, which only adds a no-op publisher when none exists.
builder.Services.AddSignalR();
builder.Services.AddSingleton<CmuExplore.Application.Common.Interfaces.IChangePublisher, CmuExplore.API.Realtime.SignalRChangePublisher>();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// `migrate`, `grant-admin <email>`, `revoke-admin <email>`: run once with the API's settings and exit (see MaintenanceCommands).
if (MaintenanceCommands.IsCommand(args))
    return await MaintenanceCommands.RunAsync(app.Services, args, Console.Out);

if (app.Environment.IsProduction() && CorsSetup.OnlyLocalOrigins(app.Configuration))
    app.Logger.LogWarning("Cors:AllowedOrigins only lists localhost origins; set Cors__AllowedOrigins__0 to the deployed frontend.");

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    try
    {
        await app.Services.MigrateDatabaseAsync();
    }
    catch (Exception ex)
    {
        // Exit cleanly with the cause: unhandled, the Alpine image would crash with exit code 139 instead.
        app.Logger.LogCritical(ex, "Startup stopped: could not migrate the database. {Hint}", StartupFailure.Explain(ex));
        return 1;
    }
}

// The sample data (demo accounts, including an admin) must never reach a real deployment.
if (app.Configuration.GetValue<bool>("Database:SeedOnStartup"))
{
    if (app.Environment.IsProduction())
        app.Logger.LogWarning("Database:SeedOnStartup is ignored in Production.");
    else
        await app.Services.SeedDevelopmentDataAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages(); // Empty 4xx/5xx responses (401, unknown route, 405 …) get problem details bodies.

if (app.Environment.IsDevelopment())
{
    // The OpenAPI document and Swagger UI exist in Development only.
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "CMU Explore API v1");
        options.DocumentTitle = "CMU Explore API";
        options.EnableDeepLinking();
    });
    app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous().ExcludeFromDescription();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<CmuExplore.API.Realtime.ChangesHub>(CmuExplore.API.Realtime.ChangesHub.Path);

// 200 "Healthy" when the API is up and PostgreSQL answers; 503 "Unhealthy" otherwise.
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(CmuExplore.Infrastructure.DependencyInjection.HealthCheckTag),
}).AllowAnonymous();

app.Run();
return 0;

public partial class Program; // Exposed for WebApplicationFactory in integration tests.
