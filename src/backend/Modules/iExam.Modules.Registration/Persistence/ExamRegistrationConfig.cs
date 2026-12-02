using iExam.Modules.Registration.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iExam.Modules.Registration.Persistence;

internal sealed class ExamRegistrationConfig : IEntityTypeConfiguration<ExamRegistration>
{
    public void Configure(EntityTypeBuilder<ExamRegistration> b)
    {
        b.ToTable("ExamRegistrations", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.RejectionReason).HasMaxLength(1000);
        b.HasIndex(x => new { x.ExaminationId, x.StudentId, x.AttemptNo }).IsUnique();
        // One active (non-cancelled/withdrawn) registration per student per examination.
        b.HasIndex(x => new { x.ExaminationId, x.StudentId })
            .IsUnique()
            .HasFilter("[Status] < 2")   // Submitted or Approved
            .HasDatabaseName("UX_ExamRegistration_Active");
        b.HasIndex(x => new { x.InstitutionId, x.ExaminationId, x.Status });
    }
}
