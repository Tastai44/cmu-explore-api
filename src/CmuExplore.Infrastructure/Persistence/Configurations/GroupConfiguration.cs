using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CmuExplore.Infrastructure.Persistence.Configurations;

internal sealed class GroupConfiguration : IEntityTypeConfiguration<Group>
{
    public void Configure(EntityTypeBuilder<Group> builder)
    {
        builder.ToTable("groups", t => t.HasCheckConstraint("ck_groups_status", ModelHelpers.EnumCheck<GroupPrivacy>("status")));

        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).IsId();
        builder.Property(g => g.Name).HasMaxLength(Limits.Title).IsRequired();
        builder.Property(g => g.HostId).IsId().IsRequired();
        builder.Property(g => g.Status).HasConversion<string>().HasMaxLength(ModelHelpers.EnumMaxLength);
        builder.Property(g => g.Details).HasMaxLength(Limits.LongText).IsRequired();
        builder.Property(g => g.CoverPhoto).HasMaxLength(Limits.FileName).IsRequired();

        builder.HasOne<User>().WithMany().HasForeignKey(g => g.HostId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(g => g.Members).WithOne().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(g => g.CreatedAtUtc);
    }
}

internal sealed class GroupMemberConfiguration : IEntityTypeConfiguration<GroupMember>
{
    public void Configure(EntityTypeBuilder<GroupMember> builder)
    {
        builder.ToTable("group_members");
        builder.HasKey(m => new { m.GroupId, m.UserId });
        builder.Property(m => m.GroupId).IsId();
        builder.Property(m => m.UserId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
