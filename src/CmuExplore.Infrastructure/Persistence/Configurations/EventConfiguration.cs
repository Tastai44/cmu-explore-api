using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CmuExplore.Infrastructure.Persistence.Configurations;

internal sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("events", t =>
        {
            t.HasCheckConstraint("ck_events_status", ModelHelpers.EnumCheck<Visibility>("status"));
            t.HasCheckConstraint("ck_events_age_range", "age_range >= 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).IsId();
        builder.Property(e => e.OwnerId).IsId().IsRequired();
        builder.Property(e => e.Title).HasMaxLength(Limits.Title).IsRequired();
        builder.Property(e => e.Location).HasMaxLength(Limits.Location).IsRequired();
        builder.Property(e => e.Topic).HasMaxLength(Limits.ShortText).IsRequired();
        builder.Property(e => e.Details).HasMaxLength(Limits.LongText).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(ModelHelpers.EnumMaxLength);
        builder.Property(e => e.CoverPhoto).HasMaxLength(Limits.FileName).IsRequired();

        builder.HasOne<User>().WithMany().HasForeignKey(e => e.OwnerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(e => e.Interests).WithOne().HasForeignKey(i => i.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(e => e.Shares).WithOne().HasForeignKey(s => s.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(e => e.Reports).WithOne().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(e => e.Participants).WithOne().HasForeignKey(p => p.EventId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => e.CreatedAtUtc);
        builder.HasIndex(e => e.StartDate);
        builder.HasIndex(e => e.Topic);
    }
}

internal sealed class EventInterestConfiguration : IEntityTypeConfiguration<EventInterest>
{
    public void Configure(EntityTypeBuilder<EventInterest> builder)
    {
        builder.ToTable("event_interests");
        builder.HasKey(i => new { i.EventId, i.UserId });
        builder.Property(i => i.EventId).IsId();
        builder.Property(i => i.UserId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class EventShareConfiguration : IEntityTypeConfiguration<EventShare>
{
    public void Configure(EntityTypeBuilder<EventShare> builder)
    {
        builder.ToTable("event_shares");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).IsId();
        builder.Property(s => s.EventId).IsId();
        builder.Property(s => s.ShareBy).IsId();
        builder.Property(s => s.ShareTo).HasMaxLength(EntityId.MaxLength).IsRequired();
        builder.Property(s => s.Status).HasMaxLength(Limits.Status).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(s => s.ShareBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => s.EventId);
    }
}

internal sealed class EventReportConfiguration : IEntityTypeConfiguration<EventReport>
{
    public void Configure(EntityTypeBuilder<EventReport> builder)
    {
        builder.ToTable("event_reports");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).IsId();
        builder.Property(r => r.EventId).IsId();
        builder.Property(r => r.ReporterId).IsId();
        builder.Property(r => r.Reason).HasMaxLength(Limits.LongText).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => r.EventId);
    }
}

internal sealed class EventParticipantConfiguration : IEntityTypeConfiguration<EventParticipant>
{
    public void Configure(EntityTypeBuilder<EventParticipant> builder)
    {
        builder.ToTable("event_participants");
        builder.HasKey(p => new { p.EventId, p.UserId });
        builder.Property(p => p.EventId).IsId();
        builder.Property(p => p.UserId).IsId();
        builder.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
