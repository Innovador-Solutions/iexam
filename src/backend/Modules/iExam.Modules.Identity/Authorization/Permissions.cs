namespace iExam.Modules.Identity.Authorization;

/// <summary>
/// The permission catalogue. Permissions are <c>&lt;module&gt;.&lt;operation&gt;</c> strings, stored as data and
/// seeded from this list, so roles are fully configurable without code changes. Mirrors the role/permission
/// matrix in docs/04-security-and-tenancy.md.
/// </summary>
public static class Permissions
{
    // Administration
    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string SettingsManage = "settings.manage";
    public const string AuditView = "audit.view";
    public const string AuditViewOverrideDetail = "audit.view-override-detail";
    public const string ReportsView = "reports.view";

    // Organization
    public const string InstitutionsManage = "institutions.manage";
    public const string CampusesManage = "campuses.manage";
    public const string VenuesManage = "venues.manage";
    public const string InstitutionProfileManage = "institution.profile.manage";

    // Academic
    public const string CoursesManage = "courses.manage";
    public const string SemestersManage = "semesters.manage";
    public const string SubjectsManage = "subjects.manage";

    // Question bank
    public const string QuestionsView = "questions.view";
    public const string QuestionsCreate = "questions.create";
    public const string QuestionsImport = "questions.import";
    public const string QuestionsCheck = "questions.check";
    public const string QuestionsApprove = "questions.approve";

    // Papers
    public const string PapersCreate = "papers.create";
    public const string PapersSubmit = "papers.submit";
    public const string PapersReview = "papers.review";
    public const string PapersApprove = "papers.approve";
    public const string PapersReject = "papers.reject";

    // Examinations & scheduling
    public const string ExaminationsSchedule = "examinations.schedule";
    public const string ExaminationsPublish = "examinations.publish";
    public const string ExaminationsCancel = "examinations.cancel";
    public const string ExaminationsOverrideParams = "examinations.override-params";
    public const string SittingsSetTime = "sittings.set-time";

    // Students, enrollment & registration
    public const string StudentsCreate = "students.create";
    public const string StudentsImport = "students.import";
    public const string EnrollmentsCreate = "enrollments.create";
    public const string EnrollmentsSubmit = "enrollments.submit";
    public const string EnrollmentsApprove = "enrollments.approve";
    public const string DocumentsUpload = "documents.upload";
    public const string DocumentsVerify = "documents.verify";
    public const string AcademicMasterVerify = "academic.master.verify";
    public const string EligibilityGenerate = "eligibility.generate";
    public const string EligibilityView = "eligibility.view";
    public const string RegistrationsSubmit = "registrations.submit";
    public const string RegistrationsApprove = "registrations.approve";
    public const string RegistrationsReject = "registrations.reject";

    // Credentials & admit cards
    public const string CredentialsGenerate = "credentials.generate";
    public const string CredentialsResend = "credentials.resend";
    public const string AdmitCardsGenerate = "admitcards.generate";
    public const string AdmitCardsDownload = "admitcards.download";

    // Attendance
    public const string AttendanceScan = "attendance.scan";
    public const string AttendanceManualOverride = "attendance.manual-override";

    // Delivery & monitoring
    public const string MonitoringView = "monitoring.view";
    public const string IncidentsManage = "incidents.manage";
    public const string TimeExtend = "time.extend";
    public const string AttemptsReopen = "attempts.reopen";
    public const string AttemptsDisqualify = "attempts.disqualify";

    // Results
    public const string ResultsView = "results.view";
    public const string ResultsRelease = "results.release";
    public const string ResultsWithhold = "results.withhold";
    public const string ResultsExport = "results.export";
    public const string ResultsOverride = "results.override";

    /// <summary>All permission codes, used by seeding and validation.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        UsersManage, RolesManage, SettingsManage, AuditView, AuditViewOverrideDetail, ReportsView,
        InstitutionsManage, CampusesManage, VenuesManage, InstitutionProfileManage,
        CoursesManage, SemestersManage, SubjectsManage,
        QuestionsView, QuestionsCreate, QuestionsImport, QuestionsCheck, QuestionsApprove,
        PapersCreate, PapersSubmit, PapersReview, PapersApprove, PapersReject,
        ExaminationsSchedule, ExaminationsPublish, ExaminationsCancel, ExaminationsOverrideParams, SittingsSetTime,
        StudentsCreate, StudentsImport, RegistrationsSubmit, RegistrationsApprove, RegistrationsReject,
        EnrollmentsCreate, EnrollmentsSubmit, EnrollmentsApprove, DocumentsUpload, DocumentsVerify,
        AcademicMasterVerify, EligibilityGenerate, EligibilityView,
        CredentialsGenerate, CredentialsResend, AdmitCardsGenerate, AdmitCardsDownload,
        AttendanceScan, AttendanceManualOverride,
        MonitoringView, IncidentsManage, TimeExtend, AttemptsReopen, AttemptsDisqualify,
        ResultsView, ResultsRelease, ResultsWithhold, ResultsExport, ResultsOverride
    ];
}
