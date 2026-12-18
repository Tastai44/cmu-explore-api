using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using CmuExplore.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CmuExplore.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", t =>
        {
            t.HasCheckConstraint("ck_users_role", ModelHelpers.EnumCheck("role", LowerCaseEnumConverter<UserRole>.Names));
            t.HasCheckConstraint("ck_users_email_lower", "email = lower(email)");
        });

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).IsId();
        builder.Property(u => u.Email).HasMaxLength(Limits.Email).IsRequired();
        builder.HasIndex(u => u.Email).IsUnique();
        builder.Property(u => u.Username).HasMaxLength(Limits.Name).IsRequired();
        builder.Property(u => u.FirstName).HasMaxLength(Limits.Name).IsRequired();
        builder.Property(u => u.LastName).HasMaxLength(Limits.Name).IsRequired();
        builder.Property(u => u.Role).HasConversion<LowerCaseEnumConverter<UserRole>>().HasMaxLength(ModelHelpers.EnumMaxLength);
        builder.Property(u => u.Faculty).HasMaxLength(Limits.ShortText).IsRequired();
        builder.Property(u => u.Year).HasMaxLength(Limits.ShortText).IsRequired();
        builder.Property(u => u.AboutMe).HasMaxLength(Limits.LongText).IsRequired();
        builder.Property(u => u.Instagram).HasMaxLength(Limits.ShortText).IsRequired();
        builder.Property(u => u.ProfilePhoto).HasMaxLength(Limits.FileName);
        builder.Property(u => u.CoverPhoto).HasMaxLength(Limits.FileName);

        builder.HasMany(u => u.Friendships).WithOne().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(u => u.SavedPosts).WithOne().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class FriendshipConfiguration : IEntityTypeConfiguration<Friendship>
{
    public void Configure(EntityTypeBuilder<Friendship> builder)
    {
        builder.ToTable("friendships", t => t.HasCheckConstraint("ck_friendships_not_self", "user_id <> friend_id"));
        builder.HasKey(f => new { f.UserId, f.FriendId });
        builder.Property(f => f.UserId).IsId();
        builder.Property(f => f.FriendId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(f => f.FriendId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SavedPostConfiguration : IEntityTypeConfiguration<SavedPost>
{
    public void Configure(EntityTypeBuilder<SavedPost> builder)
    {
        builder.ToTable("saved_posts");
        builder.HasKey(s => new { s.UserId, s.PostId });
        builder.Property(s => s.UserId).IsId();
        builder.Property(s => s.PostId).IsId();
        builder.HasOne<Post>().WithMany().HasForeignKey(s => s.PostId).OnDelete(DeleteBehavior.Cascade);
    }
}
