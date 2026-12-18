using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CmuExplore.Infrastructure.Persistence.Configurations;

internal sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        builder.ToTable("files", t => t.HasCheckConstraint("ck_files_size_bytes", $"size_bytes BETWEEN 0 AND {StoredFile.MaxBytes}"));
        builder.HasKey(f => f.Name);
        builder.Property(f => f.Name).HasMaxLength(StoredFile.MaxNameLength);
        builder.Property(f => f.ContentType).HasMaxLength(100);
        builder.Property(f => f.UploadedById).HasMaxLength(EntityId.MaxLength);
        builder.Ignore(f => f.LastModifiedUtc);
        // A user's uploads are their content: restrict, like posts.
        builder.HasOne<User>().WithMany().HasForeignKey(f => f.UploadedById).OnDelete(DeleteBehavior.Restrict);
    }
}
