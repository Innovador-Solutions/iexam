using iExam.Modules.Examinations.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iExam.Modules.Examinations.Persistence;

internal sealed class ExamPaperConfig : IEntityTypeConfiguration<ExamPaper>
{
    public void Configure(EntityTypeBuilder<ExamPaper> b)
    {
        b.ToTable("ExamPapers", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.Code).HasMaxLength(60);
        b.Property(x => x.Title).HasMaxLength(250);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Versions).WithOne().HasForeignKey(x => x.ExamPaperId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ExamPaperVersionConfig : IEntityTypeConfiguration<ExamPaperVersion>
{
    public void Configure(EntityTypeBuilder<ExamPaperVersion> b)
    {
        b.ToTable("ExamPaperVersions", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.TotalMarks).HasPrecision(9, 2);
        b.Property(x => x.PassingPercent).HasPrecision(5, 2);
        b.Property(x => x.ComprehensivePassPercent).HasPrecision(5, 2);
        b.HasIndex(x => new { x.ExamPaperId, x.VersionNo }).IsUnique();
        b.HasMany(x => x.Semesters).WithOne().HasForeignKey(x => x.PaperVersionId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Subjects).WithOne().HasForeignKey(x => x.PaperVersionId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Rules).WithOne().HasForeignKey(x => x.PaperVersionId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Approvals).WithOne().HasForeignKey(x => x.PaperVersionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PaperSemesterConfig : IEntityTypeConfiguration<PaperSemester>
{
    public void Configure(EntityTypeBuilder<PaperSemester> b)
    {
        b.ToTable("PaperSemesters", "exam");
        b.HasKey(x => new { x.PaperVersionId, x.SemesterId });
    }
}

internal sealed class PaperSubjectConfig : IEntityTypeConfiguration<PaperSubject>
{
    public void Configure(EntityTypeBuilder<PaperSubject> b)
    {
        b.ToTable("PaperSubjects", "exam");
        b.HasKey(x => new { x.PaperVersionId, x.SubjectId });
        b.Property(x => x.QuestionPercent).HasPrecision(5, 2);
        b.Property(x => x.MarksPercent).HasPrecision(5, 2);
        b.Property(x => x.MinPassPercent).HasPrecision(5, 2);
    }
}

internal sealed class PaperRuleConfig : IEntityTypeConfiguration<PaperRule>
{
    public void Configure(EntityTypeBuilder<PaperRule> b)
    {
        b.ToTable("PaperRules", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.MarksPerQuestion).HasPrecision(9, 2);
        b.Property(x => x.NegativeMarksPerQuestion).HasPrecision(9, 2);
        b.HasIndex(x => new { x.PaperVersionId, x.SubjectId, x.Difficulty, x.TopicId }).IsUnique();
    }
}

internal sealed class PaperApprovalConfig : IEntityTypeConfiguration<PaperApproval>
{
    public void Configure(EntityTypeBuilder<PaperApproval> b)
    {
        b.ToTable("PaperApprovals", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Comments).HasMaxLength(2000);
    }
}

internal sealed class PaperSnapshotConfig : IEntityTypeConfiguration<PaperSnapshot>
{
    public void Configure(EntityTypeBuilder<PaperSnapshot> b)
    {
        b.ToTable("PaperSnapshots", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.SnapshotHash).HasMaxLength(32);
        b.HasIndex(x => x.PaperVersionId).IsUnique();
        b.HasMany(x => x.Questions).WithOne().HasForeignKey(x => x.SnapshotId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SnapshotQuestionConfig : IEntityTypeConfiguration<SnapshotQuestion>
{
    public void Configure(EntityTypeBuilder<SnapshotQuestion> b)
    {
        b.ToTable("SnapshotQuestions", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Text).HasColumnType("nvarchar(max)");
        b.Property(x => x.Marks).HasPrecision(9, 2);
        b.Property(x => x.NegativeMarks).HasPrecision(9, 2);
        b.HasIndex(x => new { x.SnapshotId, x.SubjectId, x.Difficulty });
        b.HasMany(x => x.Options).WithOne().HasForeignKey(x => x.SnapshotQuestionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SnapshotOptionConfig : IEntityTypeConfiguration<SnapshotOption>
{
    public void Configure(EntityTypeBuilder<SnapshotOption> b)
    {
        b.ToTable("SnapshotOptions", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Text).HasColumnType("nvarchar(max)");
    }
}

internal sealed class ExaminationConfig : IEntityTypeConfiguration<Examination>
{
    public void Configure(EntityTypeBuilder<Examination> b)
    {
        b.ToTable("Examinations", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.Code).HasMaxLength(60);
        b.Property(x => x.Title).HasMaxLength(250);
        b.Property(x => x.MinMonthsRule).HasPrecision(6, 3);
        b.Property(x => x.ConventionVersion).HasMaxLength(40);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Semesters).WithOne().HasForeignKey(x => x.ExaminationId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Sittings).WithOne().HasForeignKey(x => x.ExaminationId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ExaminationSemesterConfig : IEntityTypeConfiguration<ExaminationSemester>
{
    public void Configure(EntityTypeBuilder<ExaminationSemester> b)
    {
        b.ToTable("ExaminationSemesters", "exam");
        b.HasKey(x => new { x.ExaminationId, x.SemesterId });
    }
}

internal sealed class SittingConfig : IEntityTypeConfiguration<Sitting>
{
    public void Configure(EntityTypeBuilder<Sitting> b)
    {
        b.ToTable("Sittings", "exam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.HasIndex(x => new { x.ExaminationId, x.ExamVenueId }).IsUnique();
    }
}
