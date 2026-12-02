using iExam.Modules.QuestionBank.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iExam.Modules.QuestionBank.Persistence;

internal sealed class QuestionConfig : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> b)
    {
        b.ToTable("Questions", "qb");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.Code).HasMaxLength(60);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => new { x.SubjectId, x.Status });
        b.HasMany(x => x.Versions).WithOne().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class QuestionVersionConfig : IEntityTypeConfiguration<QuestionVersion>
{
    public void Configure(EntityTypeBuilder<QuestionVersion> b)
    {
        b.ToTable("QuestionVersions", "qb");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.Text).HasColumnType("nvarchar(max)");
        b.Property(x => x.Explanation).HasColumnType("nvarchar(max)");
        b.Property(x => x.CheckerComments).HasMaxLength(2000);
        b.Property(x => x.Marks).HasPrecision(9, 2);
        b.Property(x => x.NegativeMarks).HasPrecision(9, 2);
        b.Property(x => x.ContentHash).HasMaxLength(32);
        b.HasIndex(x => new { x.QuestionId, x.VersionNo }).IsUnique();
        // Duplicate detection: a subject shouldn't hold two approved versions with identical content.
        b.HasIndex(x => new { x.QuestionId, x.ContentHash });
        b.HasMany(x => x.Options).WithOne().HasForeignKey(x => x.QuestionVersionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class QuestionOptionConfig : IEntityTypeConfiguration<QuestionOption>
{
    public void Configure(EntityTypeBuilder<QuestionOption> b)
    {
        b.ToTable("QuestionOptions", "qb");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Label).HasMaxLength(10);
        b.Property(x => x.Text).HasColumnType("nvarchar(max)");
        b.HasIndex(x => new { x.QuestionVersionId, x.CanonicalIndex }).IsUnique();
    }
}

internal sealed class TopicConfig : IEntityTypeConfiguration<Topic>
{
    public void Configure(EntityTypeBuilder<Topic> b)
    {
        b.ToTable("Topics", "qb");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.Name).HasMaxLength(200);
        b.HasIndex(x => new { x.SubjectId, x.Name });
    }
}

internal sealed class TagConfig : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> b)
    {
        b.ToTable("Tags", "qb");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Name).HasMaxLength(80);
        b.HasIndex(x => x.Name).IsUnique();
    }
}

internal sealed class QuestionTagConfig : IEntityTypeConfiguration<QuestionTag>
{
    public void Configure(EntityTypeBuilder<QuestionTag> b)
    {
        b.ToTable("QuestionTags", "qb");
        b.HasKey(x => new { x.QuestionVersionId, x.TagId });
    }
}

internal sealed class ImportJobConfig : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> b)
    {
        b.ToTable("ImportJobs", "qb");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.HasMany(x => x.Errors).WithOne().HasForeignKey(x => x.ImportJobId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.CreatedAtUtc);
    }
}

internal sealed class ImportRowErrorConfig : IEntityTypeConfiguration<ImportRowError>
{
    public void Configure(EntityTypeBuilder<ImportRowError> b)
    {
        b.ToTable("ImportRowErrors", "qb");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Column).HasMaxLength(60);
        b.Property(x => x.Message).HasMaxLength(500);
        b.Property(x => x.RawValue).HasMaxLength(1000);
    }
}
