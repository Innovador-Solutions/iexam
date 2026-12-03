using iExam.Modules.Registration.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iExam.Modules.Registration.Persistence;

internal sealed class StudentConfig : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> b)
    {
        b.ToTable("Students", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.StudentNo).HasMaxLength(40);
        b.Property(x => x.FullName).HasMaxLength(200);
        b.Property(x => x.FatherName).HasMaxLength(200);
        b.Property(x => x.MotherName).HasMaxLength(200);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.Mobile).HasMaxLength(40);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.NationalIdHash).HasMaxLength(32);
        b.HasIndex(x => x.StudentNo).IsUnique();
        // CNIC/B-Form unique Board-wide (filtered: only where captured).
        b.HasIndex(x => x.NationalIdHash).IsUnique().HasFilter("[NationalIdHash] IS NOT NULL");
        b.HasIndex(x => new { x.InstitutionId, x.CampusId, x.Status });
    }
}

internal sealed class AcademicMasterRecordConfig : IEntityTypeConfiguration<AcademicMasterRecord>
{
    public void Configure(EntityTypeBuilder<AcademicMasterRecord> b)
    {
        b.ToTable("AcademicMasterRecords", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.MatricRollNo).HasMaxLength(60);
        b.Property(x => x.MatricBoardName).HasMaxLength(250);
        b.Property(x => x.MatricGrade).HasMaxLength(20);
        b.Property(x => x.MatricTotalMarks).HasPrecision(9, 2);
        b.Property(x => x.MatricObtainedMarks).HasPrecision(9, 2);
        b.HasIndex(x => x.StudentId).IsUnique();   // one academic master record per student
    }
}

internal sealed class CourseEnrollmentConfig : IEntityTypeConfiguration<CourseEnrollment>
{
    public void Configure(EntityTypeBuilder<CourseEnrollment> b)
    {
        b.ToTable("CourseEnrollments", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.EnrollmentNo).HasMaxLength(40);
        b.HasIndex(x => x.EnrollmentNo).IsUnique();
        // At most one active-ish enrollment per student per course version (configurable).
        // Active statuses are Draft..Completed (0–7); Rejected/Cancelled/Withdrawn are 8–10. Filtered-index
        // predicates don't support NOT IN, so use the supported "< 8" form.
        b.HasIndex(x => new { x.StudentId, x.CourseVersionId })
            .IsUnique()
            .HasFilter("[Status] < 8")
            .HasDatabaseName("UX_Enrollment_ActivePerCourse");
        b.HasIndex(x => new { x.InstitutionId, x.CampusId, x.Status });
        b.HasMany(x => x.Documents).WithOne().HasForeignKey(x => x.EnrollmentId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class EnrollmentDocumentConfig : IEntityTypeConfiguration<EnrollmentDocument>
{
    public void Configure(EntityTypeBuilder<EnrollmentDocument> b)
    {
        b.ToTable("EnrollmentDocuments", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.HasIndex(x => new { x.EnrollmentId, x.DocType }).IsUnique();  // one marksheet, one certificate
        b.HasOne(x => x.Extraction).WithOne().HasForeignKey<DocumentExtraction>(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DocumentExtractionConfig : IEntityTypeConfiguration<DocumentExtraction>
{
    public void Configure(EntityTypeBuilder<DocumentExtraction> b)
    {
        b.ToTable("DocumentExtractions", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.Provider).HasMaxLength(80);
        b.Property(x => x.ModelVersion).HasMaxLength(60);
        b.Property(x => x.FieldsJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.RawText).HasColumnType("nvarchar(max)");
        b.Property(x => x.MinConfidence).HasPrecision(4, 3);
        b.HasIndex(x => x.DocumentId).IsUnique();
    }
}

internal sealed class DocumentVerificationConfig : IEntityTypeConfiguration<DocumentVerification>
{
    public void Configure(EntityTypeBuilder<DocumentVerification> b)
    {
        b.ToTable("DocumentVerifications", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.DiscrepancyNotes).HasMaxLength(2000);
        b.HasIndex(x => x.EnrollmentId).IsUnique();
    }
}

internal sealed class EligibilityEvaluationConfig : IEntityTypeConfiguration<EligibilityEvaluation>
{
    public void Configure(EntityTypeBuilder<EligibilityEvaluation> b)
    {
        b.ToTable("EligibilityEvaluations", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.ConventionVersion).HasMaxLength(40);
        b.Property(x => x.MinMonthsRule).HasPrecision(6, 3);
        b.Property(x => x.ReasonsJson).HasColumnType("nvarchar(max)");
        b.HasIndex(x => new { x.ExaminationId, x.StudentId });
        b.HasIndex(x => new { x.InstitutionId, x.ExaminationId, x.Eligible });
    }
}
