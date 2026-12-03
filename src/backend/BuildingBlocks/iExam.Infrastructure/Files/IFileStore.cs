using System.Security.Cryptography;

namespace iExam.Infrastructure.Files;

public sealed record StoredBlob(string Container, string StorageKey, string ContentType, long SizeBytes, string Sha256);

/// <summary>
/// Abstraction over binary storage. Prod backs onto Azure Blob (or S3-compatible / MinIO on-prem); the dev
/// implementation writes to a local folder. Documents move to an archive container after verification.
/// </summary>
public interface IFileStore
{
    Task<StoredBlob> SaveAsync(string container, byte[] content, string contentType, CancellationToken ct = default);
    Task<byte[]> OpenAsync(string container, string storageKey, CancellationToken ct = default);
    Task ArchiveAsync(string container, string storageKey, CancellationToken ct = default);
}

public sealed class LocalFileStoreOptions
{
    public const string SectionName = "FileStore";
    public string RootPath { get; set; } = "/tmp/iexam-files";
    public string ArchiveContainerSuffix { get; set; } = "-archive";
}

/// <summary>Local-filesystem file store for development/on-prem. Keys are content-addressed per container.</summary>
public sealed class LocalFileStore(LocalFileStoreOptions options) : IFileStore
{
    public async Task<StoredBlob> SaveAsync(string container, byte[] content, string contentType, CancellationToken ct = default)
    {
        var sha = Convert.ToHexStringLower(SHA256.HashData(content));
        var key = $"{sha}{GuessExtension(contentType)}";
        var dir = Path.Combine(options.RootPath, container);
        Directory.CreateDirectory(dir);
        await File.WriteAllBytesAsync(Path.Combine(dir, key), content, ct);
        return new StoredBlob(container, key, contentType, content.LongLength, sha);
    }

    public async Task<byte[]> OpenAsync(string container, string storageKey, CancellationToken ct = default)
        => await File.ReadAllBytesAsync(Path.Combine(options.RootPath, container, storageKey), ct);

    public Task ArchiveAsync(string container, string storageKey, CancellationToken ct = default)
    {
        var src = Path.Combine(options.RootPath, container, storageKey);
        var archiveDir = Path.Combine(options.RootPath, container + options.ArchiveContainerSuffix);
        Directory.CreateDirectory(archiveDir);
        var dest = Path.Combine(archiveDir, storageKey);
        if (File.Exists(src))
        {
            File.Move(src, dest, overwrite: true);
        }

        return Task.CompletedTask;
    }

    private static string GuessExtension(string contentType) => contentType switch
    {
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        "application/pdf" => ".pdf",
        _ => ".bin"
    };
}
