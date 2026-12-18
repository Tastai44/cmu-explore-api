using CmuExplore.API.IntegrationTests.Infrastructure;
using CmuExplore.Domain.Entities;
using CmuExplore.Infrastructure.Persistence;

namespace CmuExplore.API.IntegrationTests.Endpoints;

/// <summary>
/// A fresh cast for each test: <see cref="Owner"/> and <see cref="Friend"/> are friends, <see cref="Stranger"/> knows
/// nobody. <c>seed-admin</c> is the admin.
/// </summary>
public abstract class WriteTestBase(PostgresApiFactory factory) : IAsyncLifetime
{
    protected PostgresApiFactory Factory => factory;
    protected User Owner { get; } = TestData.User();
    protected User Friend { get; } = TestData.User();
    protected User Stranger { get; } = TestData.User();
    protected const string Admin = "seed-admin";

    public async Task InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        Owner.AddFriend(Friend.Id, TestData.Now);
        Friend.AddFriend(Owner.Id, TestData.Now);
        await db.SaveAsync(Owner, Friend, Stranger);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    protected HttpClient As(string userId) => factory.CreateClientFor(userId);

    protected HttpClient As(User user) => factory.CreateClientFor(user.Id);

    protected ApplicationDbContext Db() => factory.CreateDbContext();

    protected async Task<T> SaveAsync<T>(T entity) where T : class
    {
        await using var db = factory.CreateDbContext();
        await db.SaveAsync(entity);
        return entity;
    }
}
