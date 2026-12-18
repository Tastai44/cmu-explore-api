using CmuExplore.Application.Chats;
using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Events;
using CmuExplore.Application.Groups;
using CmuExplore.Application.Notifications;
using CmuExplore.Application.Posts;
using CmuExplore.Application.Users;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CmuExplore.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use-case services.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IViewerContext, ViewerContext>();

        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IUserQueries, UserQueries>();
        services.AddScoped<IPostQueries, PostQueries>();
        services.AddScoped<IEventQueries, EventQueries>();
        services.AddScoped<IGroupQueries, GroupQueries>();
        services.AddScoped<IChatQueries, ChatQueries>();
        services.AddScoped<INotificationQueries, NotificationQueries>();

        services.AddScoped<IUserCommands, UserCommands>();
        services.AddScoped<IPostCommands, PostCommands>();
        services.AddScoped<IEventCommands, EventCommands>();
        services.AddScoped<IGroupCommands, GroupCommands>();
        services.AddScoped<IChatCommands, ChatCommands>();
        services.AddScoped<INotificationCommands, NotificationCommands>();
        services.AddScoped<Files.IFileService, Files.FileService>();
        return services;
    }
}
