using iExam.Modules.Academic.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iExam.Modules.Academic.Persistence;

internal sealed class CourseConfig : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> b)
    {
        b.ToTable("Courses", "acad");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.Code).HasMaxLength(40);
        b.Property(x => x.Title).HasMaxLength(250);
        b.Property(x => x.Description).HasMaxLength(1000);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Versions).WithOne().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CourseVersionConfig : IEntityTypeConfiguration<CourseVersion>
{
    public void Configure(EntityTypeBuilder<CourseVersion> b)
    {
        b.ToTable("CourseVersions", "acad");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.CourseId, x.VersionNo }).IsUnique();
        b.HasMany(x => x.Semesters).WithOne().HasForeignKey(x => x.CourseVersionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SemesterConfig : IEntityTypeConfiguration<Semester>
{
    public void Configure(EntityTypeBuilder<Semester> b)
    {
        b.ToTable("Semesters", "acad");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.Title).HasMaxLength(150);
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.PassingPercent).HasPrecision(5, 2);
        b.HasIndex(x => new { x.CourseVersionId, x.Number }).IsUnique();
        b.HasMany(x => x.Subjects).WithOne().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SubjectConfig : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> b)
    {
        b.ToTable("Subjects", "acad");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.Code).HasMaxLength(40);
        b.Property(x => x.Title).HasMaxLength(250);
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.MaxMarks).HasPrecision(9, 2);
        b.Property(x => x.PassingMarks).HasPrecision(9, 2);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class SemesterSubjectConfig : IEntityTypeConfiguration<SemesterSubject>
{
    public void Configure(EntityTypeBuilder<SemesterSubject> b)
    {
        b.ToTable("SemesterSubjects", "acad");
        b.HasKey(x => new { x.SemesterId, x.SubjectId });
        b.Property(x => x.Weightage).HasPrecision(5, 2);
        b.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
    }
}
