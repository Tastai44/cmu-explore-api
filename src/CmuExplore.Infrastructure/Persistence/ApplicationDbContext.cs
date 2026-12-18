using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Infrastructure.Persistence;

/// <summary>
/// The PostgreSQL database. It has no tables yet: entities, configurations and the first migration arrive in
/// phase 1 (see BACKEND_PLAN.md §6). In phase 0 it backs the database health check.
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options);
