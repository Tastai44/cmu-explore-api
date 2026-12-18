namespace CmuExplore.Application.Common.Interfaces;

/// <summary>
/// Tells connected clients which tables changed (BACKEND_PLAN.md phase 7), so they re-fetch instead of polling.
/// Only table names are sent, never data: each client re-reads through the API, which applies its visibility rules.
/// </summary>
public interface IChangePublisher
{
    Task PublishAsync(IReadOnlyCollection<string> tables, CancellationToken cancellationToken);
}

/// <summary>The frontend's table names (<c>src/data/local/store.ts</c>), plus <c>files</c>.</summary>
public static class ChangeTables
{
    public const string Users = "users";
    public const string Posts = "posts";
    public const string Events = "events";
    public const string Groups = "groups";
    public const string Notifications = "notifications";
    public const string Messages = "messages";
    public const string GroupMessages = "groupMessages";
    public const string MessageNotifications = "messageNotifications";
    public const string GroupMessageNotifications = "groupMessageNotifications";
    public const string Files = "files";
}
