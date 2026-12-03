using iExam.Modules.Registration.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iExam.Modules.Registration.Persistence;

internal sealed class ExamCredentialConfig : IEntityTypeConfiguration<ExamCredential>
{
    public void Configure(EntityTypeBuilder<ExamCredential> b)
    {
        b.ToTable("ExamCredentials", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.SecretHmac).HasMaxLength(32);
        b.Property(x => x.SecretEnc).HasMaxLength(128);
        // One active credential per registration.
        b.HasIndex(x => x.RegistrationId).IsUnique().HasFilter("[Status] = 0").HasDatabaseName("UX_Credential_ActivePerRegistration");
    }
}

internal sealed class AdmitCardConfig : IEntityTypeConfiguration<AdmitCard>
{
    public void Configure(EntityTypeBuilder<AdmitCard> b)
    {
        b.ToTable("AdmitCards", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.RegistrationId, x.Version }).IsUnique();
        b.HasOne(x => x.QrToken).WithOne().HasForeignKey<QrToken>(x => x.AdmitCardId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class QrTokenConfig : IEntityTypeConfiguration<QrToken>
{
    public void Configure(EntityTypeBuilder<QrToken> b)
    {
        b.ToTable("QrTokens", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.TokenHash).HasMaxLength(32);
        b.HasIndex(x => x.TokenHash).IsUnique();
    }
}

internal sealed class AttendanceConfig : IEntityTypeConfiguration<Attendance>
{
    public void Configure(EntityTypeBuilder<Attendance> b)
    {
        b.ToTable("Attendance", "reg");
        b.HasKey(x => x.RegistrationId);                       // PK = registration → no duplicate attendance
        b.Property(x => x.RegistrationId).ValueGeneratedNever();
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.DeviceId).HasMaxLength(128);
        b.HasIndex(x => new { x.ExamVenueId, x.Status });
    }
}

internal sealed class AttendanceEventConfig : IEntityTypeConfiguration<AttendanceEvent>
{
    public void Configure(EntityTypeBuilder<AttendanceEvent> b)
    {
        b.ToTable("AttendanceEvents", "reg");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Note).HasMaxLength(1000);
        b.HasIndex(x => x.RegistrationId);
    }
}
