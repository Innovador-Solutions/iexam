using iExam.Modules.Delivery.Domain;

namespace iExam.Modules.Delivery.Application;

public sealed record LoginRequest(string EnrollmentNo, string Cnic, string Password);
public sealed record LoginResponse(string Token, DateTimeOffset ExpiresUtc);

public sealed record StartResponse(
    long Id, Guid PublicId, DateTimeOffset StartedAtUtc, DateTimeOffset DeadlineUtc,
    DateTimeOffset ServerNowUtc, bool Resumed);

public sealed record PaperItem(short SlotNo, QuestionType Type, byte OptionCount, string OptionOrder, long SubjectId);
public sealed record SavedAnswer(short SlotNo, int SelectedMask, bool MarkedForReview, int ClientSeq);
public sealed record PaperResponse(
    long AttemptId, DateTimeOffset DeadlineUtc, DateTimeOffset ServerNowUtc,
    IReadOnlyList<PaperItem> Items, IReadOnlyList<SavedAnswer> Answers);

public sealed record AnswerEntry(short SlotNo, int SelectedMask, bool MarkedForReview, int ClientSeq);
public sealed record SaveAnswersRequest(IReadOnlyList<AnswerEntry> Entries);
public sealed record SaveResponse(int AckedSeq, DateTimeOffset ServerNowUtc);

public sealed record SubmitResponse(decimal TotalMarks, decimal Obtained, decimal Percent, byte Outcome, bool AlreadyFinal);
