using System.Security.Cryptography;
using iExam.Modules.Registration.Domain;

namespace iExam.Modules.Registration.Documents;

/// <summary>
/// Deterministic placeholder extractor used until the real OCR engine is chosen and tuned on the client's
/// sample certificates. It returns a plausible, stable set of matric fields (derived from a hash of the
/// uploaded bytes) with varied confidences — including some below the highlight threshold — so the manual
/// verification workflow (low-confidence highlighting, cross-document discrepancy handling, corrections) is
/// fully exercisable now. It performs NO real OCR and must not be used in production.
/// </summary>
public sealed class StubDocumentExtractor : IDocumentExtractor
{
    public Task<DocumentExtractionResult> ExtractAsync(
        byte[] content, string contentType, MatricDocType docType, CancellationToken ct = default)
    {
        var seed = BitConverter.ToUInt32(SHA256.HashData(content), 0);
        var rng = new Random(unchecked((int)seed));

        decimal Conf() => Math.Round((decimal)(0.70 + rng.NextDouble() * 0.29), 2);

        var year = 2015 + (int)(seed % 8);
        var fields = new List<ExtractedField>
        {
            new(MatricFields.FullName, "SPECIMEN CANDIDATE", Conf()),
            new(MatricFields.FatherName, "SPECIMEN FATHER", Conf()),
            new(MatricFields.RollNo, (100000 + seed % 900000).ToString(System.Globalization.CultureInfo.InvariantCulture), Conf()),
            new(MatricFields.BoardName, "BOARD OF INTERMEDIATE & SECONDARY EDUCATION", Conf()),
            new(MatricFields.PassingYear, year.ToString(System.Globalization.CultureInfo.InvariantCulture), Conf()),
            // Matric exam typically sits around March-April.
            new(MatricFields.ExamDate, $"{year}-04-15", Math.Round((decimal)(0.55 + rng.NextDouble() * 0.2), 2)),
            new(MatricFields.TotalMarks, "1100", Conf()),
            new(MatricFields.ObtainedMarks, (700 + seed % 350).ToString(System.Globalization.CultureInfo.InvariantCulture), Conf()),
            new(MatricFields.Grade, "A", Conf()),
        };

        var provider = "stub-extractor";
        var raw = $"[{docType}] specimen OCR text — not real extraction.";
        return Task.FromResult(new DocumentExtractionResult(provider, "0.0-stub", fields, raw));
    }
}
