using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CmuExplore.Infrastructure.Persistence.Configurations;

internal sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        builder.ToTable("posts", t => t.HasCheckConstraint("ck_posts_status", ModelHelpers.EnumCheck<Visibility>("status")));

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).IsId();
        builder.Property(p => p.OwnerId).IsId().IsRequired();
        builder.Property(p => p.GroupId).HasMaxLength(EntityId.MaxLength);
        builder.Property(p => p.Caption).HasMaxLength(Limits.LongText).IsRequired();
        builder.Property(p => p.Hashtag).HasMaxLength(Limits.ShortText).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(ModelHelpers.EnumMaxLength);
        builder.Property(p => p.Photos).IsRequired();
        builder.Property(p => p.Emoji).HasMaxLength(Limits.Emoji).IsRequired();
        builder.Property(p => p.Location).HasMaxLength(Limits.Location).IsRequired();

        // Content outlives nobody: a user with posts can't be deleted until the posts are.
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.Restrict);
        // Deleting a group deletes its posts (and, through them, their notifications and saved entries).
        builder.HasOne<Group>().WithMany().HasForeignKey(p => p.GroupId).OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(p => p.Likes).WithOne().HasForeignKey(l => l.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Comments).WithOne().HasForeignKey(c => c.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Shares).WithOne().HasForeignKey(s => s.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Reports).WithOne().HasForeignKey(r => r.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Participants).WithOne().HasForeignKey(p => p.PostId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.CreatedAtUtc); // feed order: newest first
        builder.HasIndex(p => p.Hashtag);
        builder.HasIndex(p => p.PostDate);
    }
}

internal sealed class PostLikeConfiguration : IEntityTypeConfiguration<PostLike>
{
    public void Configure(EntityTypeBuilder<PostLike> builder)
    {
        builder.ToTable("post_likes");
        builder.HasKey(l => new { l.PostId, l.UserId });
        builder.Property(l => l.PostId).IsId();
        builder.Property(l => l.UserId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PostCommentConfiguration : IEntityTypeConfiguration<PostComment>
{
    public void Configure(EntityTypeBuilder<PostComment> builder)
    {
        builder.ToTable("post_comments");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).IsId();
        builder.Property(c => c.PostId).IsId();
        builder.Property(c => c.AuthorId).IsId();
        builder.Property(c => c.Text).HasMaxLength(Limits.LongText).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.PostId, c.CreatedAtUtc });
    }
}

internal sealed class PostShareConfiguration : IEntityTypeConfiguration<PostShare>
{
    public void Configure(EntityTypeBuilder<PostShare> builder)
    {
        builder.ToTable("post_shares");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).IsId();
        builder.Property(s => s.PostId).IsId();
        builder.Property(s => s.ShareBy).IsId();
        builder.Property(s => s.ShareTo).HasMaxLength(EntityId.MaxLength).IsRequired(); // user id, group id or ""
        builder.Property(s => s.Status).HasMaxLength(Limits.Status).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.ShareBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => s.PostId);
    }
}

internal sealed class PostReportConfiguration : IEntityTypeConfiguration<PostReport>
{
    public void Configure(EntityTypeBuilder<PostReport> builder)
    {
        builder.ToTable("post_reports");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).IsId();
        builder.Property(r => r.PostId).IsId();
        builder.Property(r => r.ReporterId).IsId();
        builder.Property(r => r.Reason).HasMaxLength(Limits.LongText).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => r.PostId);
    }
}

internal sealed class PostParticipantConfiguration : IEntityTypeConfiguration<PostParticipant>
{
    public void Configure(EntityTypeBuilder<PostParticipant> builder)
    {
        builder.ToTable("post_participants");
        builder.HasKey(p => new { p.PostId, p.UserId });
        builder.Property(p => p.PostId).IsId();
        builder.Property(p => p.UserId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
