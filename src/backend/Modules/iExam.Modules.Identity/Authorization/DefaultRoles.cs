using iExam.Modules.Identity.Domain;
using static iExam.Modules.Identity.Authorization.Permissions;

namespace iExam.Modules.Identity.Authorization;

/// <summary>
/// The default roles seeded on first run (brief §7), each with its permission set from the matrix in
/// docs/04. These are system roles: the Board can edit their permissions but not delete them. Scope is set
/// per assignment, so "own institution/campus" restrictions come from the assignment, not the role.
/// </summary>
public static class DefaultRoles
{
    public const string BoardAdministrator = "board-admin";
    public const string ExamSetter = "exam-setter";
    public const string ExamChecker = "exam-checker";
    public const string ExamRegistrar = "exam-registrar";
    public const string ExamController = "exam-controller";
    public const string ControllerAssistant = "controller-assistant";
    public const string Invigilator = "invigilator";
    public const string InstitutionAdministrator = "institution-admin";
    public const string Factotum = "factotum";

    public sealed record RoleDefinition(string Code, string Name, RoleLevel Level, string[] Permissions);

    public static readonly IReadOnlyList<RoleDefinition> All =
    [
        new(BoardAdministrator, "Board Administrator", RoleLevel.Board,
        [
            UsersManage, RolesManage, SettingsManage, AuditView, AuditViewOverrideDetail, ReportsView,
            InstitutionsManage, CampusesManage, VenuesManage,
            CoursesManage, SemestersManage, SubjectsManage,
            ExaminationsSchedule, ExaminationsPublish, ExaminationsCancel, ExaminationsOverrideParams
        ]),
        new(ExamSetter, "Exam Setter", RoleLevel.Board,
        [
            QuestionsView, QuestionsCreate, QuestionsImport,
            PapersCreate, PapersSubmit
        ]),
        new(ExamChecker, "Exam Checker", RoleLevel.Board,
        [
            QuestionsView, QuestionsCheck, QuestionsApprove,
            PapersReview, PapersApprove, PapersReject
        ]),
        new(ExamRegistrar, "Exam Registrar", RoleLevel.Board,
        [
            VenuesManage, ExaminationsSchedule, ExaminationsPublish, ExaminationsCancel, SittingsSetTime,
            StudentsCreate, RegistrationsApprove, RegistrationsReject, EnrollmentsApprove,
            EligibilityGenerate, EligibilityView,
            CredentialsGenerate, CredentialsResend, AdmitCardsGenerate, AdmitCardsDownload,
            AttendanceScan, AttendanceManualOverride, ReportsView, ResultsView, ResultsExport
        ]),
        new(ExamController, "Exam Controller", RoleLevel.Board,
        [
            SittingsSetTime, MonitoringView, IncidentsManage, TimeExtend, AttemptsReopen, AttemptsDisqualify,
            AttendanceScan, AttendanceManualOverride, EligibilityGenerate, EligibilityView,
            ResultsView, ResultsRelease, ResultsWithhold, ResultsExport, ResultsOverride,
            ExaminationsOverrideParams, ReportsView
        ]),
        new(ControllerAssistant, "Exam Controller Assistant", RoleLevel.Board,
        [
            SittingsSetTime, MonitoringView, AttendanceScan,
            ResultsView, ResultsExport, ReportsView
        ]),
        new(Invigilator, "Center Invigilator", RoleLevel.Board,
        [
            AttendanceScan, MonitoringView
        ]),
        new(InstitutionAdministrator, "Institution Administrator", RoleLevel.Institution,
        [
            UsersManage, InstitutionProfileManage, StudentsCreate, StudentsImport,
            RegistrationsSubmit, EnrollmentsCreate, EnrollmentsSubmit, DocumentsUpload, DocumentsVerify,
            AcademicMasterVerify, AdmitCardsDownload, ResultsView, ResultsExport, ReportsView
        ]),
        new(Factotum, "Factotum / Institution Representative", RoleLevel.Institution,
        [
            StudentsCreate, StudentsImport, RegistrationsSubmit,
            EnrollmentsCreate, EnrollmentsSubmit, DocumentsUpload, DocumentsVerify, AcademicMasterVerify,
            AdmitCardsDownload, ResultsView, ResultsExport, ReportsView
        ])
    ];
}
