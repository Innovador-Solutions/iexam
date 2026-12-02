using iExam.Modules.Results.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iExam.Modules.Results.Persistence;

internal sealed class ResultConfig : IEntityTypeConfiguration<Result>
{
    public void Configure(EntityTypeBuilder<Result> b)
    {
        b.ToTable("Results", "res");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.TotalMarks).HasPrecision(9, 2);
        b.Property(x => x.Obtained).HasPrecision(9, 2);
        b.Property(x => x.Percent).HasPrecision(5, 2);
        b.Property(x => x.Grade).HasMaxLength(10);
        // Exactly one current result per attempt.
        b.HasIndex(x => x.AttemptId).IsUnique().HasFilter("[IsCurrent] = 1").HasDatabaseName("UX_Result_CurrentPerAttempt");
        b.HasIndex(x => new { x.ExaminationId, x.InstitutionId, x.Outcome });
        b.HasMany(x => x.Subjects).WithOne().HasForeignKey(x => x.ResultId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SubjectResultConfig : IEntityTypeConfiguration<SubjectResult>
{
    public void Configure(EntityTypeBuilder<SubjectResult> b)
    {
        b.ToTable("SubjectResults", "res");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Max).HasPrecision(9, 2);
        b.Property(x => x.Obtained).HasPrecision(9, 2);
        b.Property(x => x.Percent).HasPrecision(5, 2);
        b.HasIndex(x => new { x.ResultId, x.SubjectId }).IsUnique();
    }
}

internal sealed class GradeSchemeConfig : IEntityTypeConfiguration<GradeScheme>
{
    public void Configure(EntityTypeBuilder<GradeScheme> b)
    {
        b.ToTable("GradeSchemes", "res");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Code).HasMaxLength(40);
        b.Property(x => x.Name).HasMaxLength(150);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Bands).WithOne().HasForeignKey(x => x.GradeSchemeId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class GradeBandConfig : IEntityTypeConfiguration<GradeBand>
{
    public void Configure(EntityTypeBuilder<GradeBand> b)
    {
        b.ToTable("GradeBands", "res");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Code).HasMaxLength(10);
        b.Property(x => x.Label).HasMaxLength(60);
        b.Property(x => x.MinPercent).HasPrecision(5, 2);
    }
}

internal sealed class ResultCardConfig : IEntityTypeConfiguration<ResultCard>
{
    public void Configure(EntityTypeBuilder<ResultCard> b)
    {
        b.ToTable("ResultCards", "res");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasIndex(x => new { x.ResultId, x.Revision }).IsUnique();
    }
}
