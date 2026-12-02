namespace iExam.Infrastructure.Files;

/// <summary>Metadata for a stored binary (photo, document, PDF). Bytes live in the file store, not the DB.</summary>
public sealed class FileObject
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public required string Container { get; set; }
    public required string StorageKey { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public required string Sha256 { get; set; }
    public bool Archived { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public long? CreatedBy { get; set; }
}
