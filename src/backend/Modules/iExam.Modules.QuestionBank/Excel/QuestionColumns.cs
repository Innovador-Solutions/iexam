using iExam.Modules.QuestionBank.Domain;

namespace iExam.Modules.QuestionBank.Excel;

/// <summary>Column headers for the three import templates, kept in one place so builder and parser agree.</summary>
public static class QuestionColumns
{
    public const string QuestionCode = "Question Code";
    public const string CourseCode = "Course Code";
    public const string Semester = "Semester";
    public const string SubjectCode = "Subject Code";
    public const string Topic = "Topic";
    public const string Question = "Question";
    public const string Difficulty = "Difficulty";
    public const string Marks = "Marks";
    public const string NegativeMarks = "Negative Marks";
    public const string Explanation = "Explanation";
    public const string Tags = "Tags";
    public const string CorrectAnswer = "Correct Answer";        // TRUE/FALSE template
    public const string CorrectOption = "Correct Option";        // Single template (A/B/C/D/E)
    public const string CorrectOptions = "Correct Options";      // Multiple template (A,C,D)
    public const string OptionA = "Option A";
    public const string OptionB = "Option B";
    public const string OptionC = "Option C";
    public const string OptionD = "Option D";
    public const string OptionE = "Option E (Optional)";

    public static readonly string[] Common =
        [QuestionCode, CourseCode, Semester, SubjectCode, Topic, Question, Difficulty, Marks, NegativeMarks, Explanation, Tags];

    public static readonly string[] OptionCols = [OptionA, OptionB, OptionC, OptionD, OptionE];

    public static string[] For(QuestionType type) => type switch
    {
        QuestionType.TrueFalse =>
            [QuestionCode, CourseCode, Semester, SubjectCode, Topic, Question, Difficulty, Marks, NegativeMarks, CorrectAnswer, Explanation, Tags],
        QuestionType.SingleChoice =>
            [QuestionCode, CourseCode, Semester, SubjectCode, Topic, Question, OptionA, OptionB, OptionC, OptionD, OptionE, CorrectOption, Difficulty, Marks, NegativeMarks, Explanation, Tags],
        QuestionType.MultipleChoice =>
            [QuestionCode, CourseCode, Semester, SubjectCode, Topic, Question, OptionA, OptionB, OptionC, OptionD, OptionE, CorrectOptions, Difficulty, Marks, NegativeMarks, Explanation, Tags],
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}
