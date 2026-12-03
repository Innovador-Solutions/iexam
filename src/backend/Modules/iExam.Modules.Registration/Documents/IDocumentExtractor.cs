using iExam.Modules.Registration.Domain;

namespace iExam.Modules.Registration.Documents;

/// <summary>One extracted field with the engine's confidence (0–1).</summary>
public sealed record ExtractedField(string Name, string? Value, decimal Confidence);

public sealed record DocumentExtractionResult(
    string Provider,
    string? ModelVersion,
    IReadOnlyList<ExtractedField> Fields,
    string? RawText)
{
    public decimal MinConfidence => Fields.Count == 0 ? 0m : Fields.Min(f => f.Confidence);
}

/// <summary>
/// OCR/document-understanding engine abstraction. Swappable (Azure AI Document Intelligence, on-prem OSS, …)
/// without touching the verification workflow or schema. The engine extracts; it never approves.
/// </summary>
public interface IDocumentExtractor
{
    Task<DocumentExtractionResult> ExtractAsync(
        byte[] content, string contentType, MatricDocType docType, CancellationToken ct = default);
}

/// <summary>Well-known extracted field names, so the UI and verification logic agree on keys.</summary>
public static class MatricFields
{
    public const string FullName = "FullName";
    public const string FatherName = "FatherName";
    public const string RollNo = "RollNo";
    public const string BoardName = "BoardName";
    public const string PassingYear = "PassingYear";
    public const string ExamDate = "ExamDate";
    public const string TotalMarks = "TotalMarks";
    public const string ObtainedMarks = "ObtainedMarks";
    public const string Grade = "Grade";
}
