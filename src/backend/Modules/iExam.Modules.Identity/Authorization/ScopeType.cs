namespace iExam.Modules.Identity.Authorization;

/// <summary>
/// The dimension a role assignment is scoped to. A permission check succeeds when the assignment's scope
/// "covers" the target resource's scope chain (e.g. a Campus scope covers resources in that campus; an
/// Institution scope covers all its campuses; Board covers everything).
/// </summary>
public enum ScopeType
{
    Board = 0,
    Institution = 1,
    Campus = 2,
    Course = 3,
    Semester = 4,
    Subject = 5,
    ExamPaper = 6,
    Examination = 7,
    ExamVenue = 8
}
