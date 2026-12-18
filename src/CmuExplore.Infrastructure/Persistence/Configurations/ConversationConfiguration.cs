using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using CmuExplore.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CmuExplore.Infrastructure.Persistence.Configurations;

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("conversations", t =>
        {
            t.HasCheckConstraint("ck_conversations_kind",
                ModelHelpers.EnumCheck("kind", LowerCaseEnumConverter<ConversationKind>.Names));
            // A group chat belongs to a group; a direct chat doesn't.
            t.HasCheckConstraint("ck_conversations_group", "(kind = 'group') = (group_id IS NOT NULL)");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).IsId();
        builder.Property(c => c.Kind).HasConversion<LowerCaseEnumConverter<ConversationKind>>().HasMaxLength(ModelHelpers.EnumMaxLength);
        builder.Property(c => c.GroupId).HasMaxLength(EntityId.MaxLength);
        builder.Property(c => c.StartedById).HasMaxLength(EntityId.MaxLength);

        // One chat per group, deleted with the group.
        builder.HasIndex(c => c.GroupId).IsUnique();
        builder.HasOne<Group>().WithMany().HasForeignKey(c => c.GroupId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.StartedById).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Participants).WithOne().HasForeignKey(p => p.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Messages).WithOne().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ConversationParticipantConfiguration : IEntityTypeConfiguration<ConversationParticipant>
{
    public void Configure(EntityTypeBuilder<ConversationParticipant> builder)
    {
        builder.ToTable("conversation_participants");
        builder.HasKey(p => new { p.ConversationId, p.UserId });
        builder.Property(p => p.ConversationId).IsId();
        builder.Property(p => p.UserId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("messages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).UseIdentityAlwaysColumn();
        builder.Property(m => m.ConversationId).IsId();
        builder.Property(m => m.SenderId).IsId();
        builder.Property(m => m.ReceiverId).HasMaxLength(EntityId.MaxLength);
        builder.Property(m => m.Text).HasMaxLength(Limits.LongText).IsRequired();
        builder.Property(m => m.Emoji).HasMaxLength(Limits.Emoji).IsRequired();
        builder.Property(m => m.Photos).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.SenderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.ReceiverId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.ConversationId, m.Id });
    }
}
