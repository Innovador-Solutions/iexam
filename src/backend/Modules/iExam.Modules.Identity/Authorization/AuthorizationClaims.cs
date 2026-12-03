namespace iExam.Modules.Identity.Authorization;

/// <summary>Claim types issued into the authenticated principal, read by authorization and tenant context.</summary>
public static class AuthorizationClaims
{
    /// <summary>One claim per granted permission code.</summary>
    public const string Permission = "iexam:perm";

    /// <summary>"1" when the subject has Board scope (sees all institutions).</summary>
    public const string BoardScope = "iexam:board";

    /// <summary>One claim per institution id the subject may access.</summary>
    public const string Institution = "iexam:inst";

    /// <summary>One claim per campus id when the subject is campus-restricted.</summary>
    public const string Campus = "iexam:campus";

    /// <summary>The subject's primary display role (for audit/UI only).</summary>
    public const string PrimaryRole = "iexam:role";
}
