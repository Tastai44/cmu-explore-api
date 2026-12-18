using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CmuExplore.Infrastructure.Persistence.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications", t =>
            t.HasCheckConstraint("ck_notifications_one_content", "(post_id IS NULL) <> (event_id IS NULL)"));

        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).IsId();
        builder.Property(n => n.PostId).HasMaxLength(EntityId.MaxLength);
        builder.Property(n => n.EventId).HasMaxLength(EntityId.MaxLength);
        builder.Property(n => n.ActionMessage).HasMaxLength(Limits.LongText).IsRequired();
        builder.Property(n => n.ActionById).IsId().IsRequired();
        builder.Property(n => n.ActionToId).HasMaxLength(EntityId.MaxLength);
        builder.Property(n => n.Status).HasMaxLength(Limits.Status).IsRequired();
        builder.Property(n => n.SourceId).HasMaxLength(EntityId.MaxLength);
        builder.Ignore(n => n.ContentId);

        // Deleting the post or event deletes its notifications.
        builder.HasOne<Post>().WithMany().HasForeignKey(n => n.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Event>().WithMany().HasForeignKey(n => n.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.ActionById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.ActionToId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(n => n.Recipients).WithOne().HasForeignKey(r => r.NotificationId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => n.SourceId);
        builder.HasIndex(n => n.CreatedAtUtc);
    }
}

internal sealed class NotificationRecipientConfiguration : IEntityTypeConfiguration<NotificationRecipient>
{
    public void Configure(EntityTypeBuilder<NotificationRecipient> builder)
    {
        builder.ToTable("notification_recipients");
        builder.HasKey(r => new { r.NotificationId, r.UserId });
        builder.Property(r => r.NotificationId).IsId();
        builder.Property(r => r.UserId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class MessageNotificationConfiguration : IEntityTypeConfiguration<MessageNotification>
{
    public void Configure(EntityTypeBuilder<MessageNotification> builder)
    {
        builder.ToTable("message_notifications", t =>
            t.HasCheckConstraint("ck_message_notifications_not_self", "sender_id <> receiver_id"));
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).IsId();
        builder.Property(n => n.ConversationId).IsId();
        builder.Property(n => n.SenderId).IsId();
        builder.Property(n => n.ReceiverId).IsId();
        builder.Property(n => n.Message).HasMaxLength(Limits.LongText).IsRequired();

        builder.HasIndex(n => new { n.SenderId, n.ReceiverId }).IsUnique(); // one per sender -> receiver
        builder.HasIndex(n => n.ReceiverId);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(n => n.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.SenderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.ReceiverId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class GroupMessageNotificationConfiguration : IEntityTypeConfiguration<GroupMessageNotification>
{
    public void Configure(EntityTypeBuilder<GroupMessageNotification> builder)
    {
        builder.ToTable("group_message_notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).IsId();
        builder.Property(n => n.ConversationId).IsId();
        builder.Property(n => n.GroupId).IsId();
        builder.Property(n => n.SenderId).IsId();
        builder.Property(n => n.Message).HasMaxLength(Limits.LongText).IsRequired();

        builder.HasIndex(n => new { n.SenderId, n.GroupId }).IsUnique(); // one per sender -> group
        builder.HasOne<Conversation>().WithMany().HasForeignKey(n => n.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Group>().WithMany().HasForeignKey(n => n.GroupId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.SenderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(n => n.Recipients).WithOne().HasForeignKey(r => r.NotificationId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class GroupMessageNotificationRecipientConfiguration : IEntityTypeConfiguration<GroupMessageNotificationRecipient>
{
    public void Configure(EntityTypeBuilder<GroupMessageNotificationRecipient> builder)
    {
        builder.ToTable("group_message_notification_recipients");
        builder.HasKey(r => new { r.NotificationId, r.UserId });
        builder.Property(r => r.NotificationId).IsId();
        builder.Property(r => r.UserId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
