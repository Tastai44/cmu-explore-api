using System.Text.Json.Serialization;
using CmuExplore.API.Infrastructure;
using CmuExplore.Application;
using CmuExplore.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers(options => options.Filters.Add(new ProblemJsonResultFilter()))
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// The OpenAPI document generator reads these options, so enums are documented as strings too.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddFrontendCors(builder.Configuration);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(); // Empty 4xx/5xx responses (unknown route, 405 …) get problem details bodies.

if (app.Environment.IsDevelopment())
{
    // The OpenAPI document and Swagger UI exist in Development only.
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "CMU Explore API v1");
        options.DocumentTitle = "CMU Explore API";
        options.EnableDeepLinking();
    });
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors();

app.MapControllers();

// 200 "Healthy" when the API is up and PostgreSQL answers; 503 "Unhealthy" otherwise.
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(CmuExplore.Infrastructure.DependencyInjection.HealthCheckTag),
});

app.Run();

public partial class Program; // Exposed for WebApplicationFactory in integration tests.
