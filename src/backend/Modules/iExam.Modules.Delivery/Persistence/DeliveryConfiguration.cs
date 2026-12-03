using iExam.Modules.Delivery.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace iExam.Modules.Delivery.Persistence;

internal sealed class AttemptConfig : IEntityTypeConfiguration<Attempt>
{
    public void Configure(EntityTypeBuilder<Attempt> b)
    {
        b.ToTable("Attempts", "dlv");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasAlternateKey(x => x.PublicId);
        b.Property(x => x.RowVersion).IsRowVersion();
        // At most one in-progress attempt per registration.
        b.HasIndex(x => x.RegistrationId)
            .IsUnique()
            .HasFilter("[Status] = 0")
            .HasDatabaseName("UX_Attempt_OneInProgress");
        // Auto-submit sweeper: expired, still in progress.
        b.HasIndex(x => x.DeadlineUtc)
            .HasFilter("[Status] = 0")
            .HasDatabaseName("IX_Attempt_Deadline_InProgress");
    }
}

internal sealed class CandidatePaperConfig : IEntityTypeConfiguration<CandidatePaper>
{
    public void Configure(EntityTypeBuilder<CandidatePaper> b)
    {
        b.ToTable("CandidatePapers", "dlv");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.HasIndex(x => x.RegistrationId).IsUnique();
        b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.CandidatePaperId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CandidatePaperItemConfig : IEntityTypeConfiguration<CandidatePaperItem>
{
    public void Configure(EntityTypeBuilder<CandidatePaperItem> b)
    {
        // Narrow clustered key on (paper, slot); no extra indexes on this read-heavy child.
        b.ToTable("CandidatePaperItems", "dlv");
        b.HasKey(x => new { x.CandidatePaperId, x.SlotNo });
        b.Property(x => x.OptionOrder).HasMaxLength(64).IsUnicode(false);
    }
}

internal sealed class CandidateAnswerConfig : IEntityTypeConfiguration<CandidateAnswer>
{
    public void Configure(EntityTypeBuilder<CandidateAnswer> b)
    {
        // Clustered PK (attempt, slot): the autosave upsert target. No secondary indexes (write-optimized).
        b.ToTable("CandidateAnswers", "dlv");
        b.HasKey(x => new { x.AttemptId, x.SlotNo });
    }
}

internal sealed class LoadExamConfig : IEntityTypeConfiguration<LoadExam>
{
    public void Configure(EntityTypeBuilder<LoadExam> b)
    {
        b.ToTable("LoadExams", "dlv");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Title).HasMaxLength(200);
    }
}

internal sealed class LoadCandidateConfig : IEntityTypeConfiguration<LoadCandidate>
{
    public void Configure(EntityTypeBuilder<LoadCandidate> b)
    {
        b.ToTable("LoadCandidates", "dlv");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.EnrollmentNo).HasMaxLength(40).IsUnicode(false);
        b.Property(x => x.Cnic).HasMaxLength(32);
        b.Property(x => x.PasswordHmac).HasMaxLength(32);
        b.HasIndex(x => x.EnrollmentNo).IsUnique();
    }
}

internal sealed class AttemptScoreConfig : IEntityTypeConfiguration<AttemptScore>
{
    public void Configure(EntityTypeBuilder<AttemptScore> b)
    {
        b.ToTable("AttemptScores", "dlv");
        b.HasKey(x => x.AttemptId);
        b.Property(x => x.AttemptId).ValueGeneratedNever();  // 1:1 with Attempt, not an identity
    }
}
