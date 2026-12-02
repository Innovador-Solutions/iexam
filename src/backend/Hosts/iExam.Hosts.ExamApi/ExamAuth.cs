using iExam.Modules.Delivery.Security;

namespace iExam.Hosts.ExamApi;

/// <summary>
/// Minimal exam-session authentication for the Phase-2 spike: validates the signed bearer token issued at
/// login and yields the candidate id. (Phase 7 replaces this with a cookie-based ExamSession scheme that
/// also enforces single active session and attendance.)
/// </summary>
public static class ExamAuth
{
    public static bool TryGetCandidate(HttpContext http, ExamSessionTokenService tokens, out long candidateId)
    {
        candidateId = 0;
        string? header = http.Request.Headers.Authorization;
        if (string.IsNullOrEmpty(header) || !header.StartsWith("Bearer ", StringComparison.Ordinal))
        {
            return false;
        }

        var token = header["Bearer ".Length..].Trim();
        return tokens.TryValidate(token, out candidateId);
    }
}
