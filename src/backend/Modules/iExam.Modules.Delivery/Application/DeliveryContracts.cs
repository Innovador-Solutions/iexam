using iExam.Modules.Delivery.Domain;

namespace iExam.Modules.Delivery.Application;

public sealed record LoginRequest(string EnrollmentNo, string Cnic, string Password);
public sealed record LoginResponse(string Token, DateTimeOffset ExpiresUtc);

public sealed record StartResponse(
    long Id, Guid PublicId, DateTimeOffset StartedAtUtc, DateTimeOffset DeadlineUtc,
    DateTimeOffset ServerNowUtc, bool Resumed);

/// <summary>One answer option as shown to the candidate. Carries the canonical index (so the client can build
/// the canonical selection mask the server scores against) and the text — never whether it is correct.</summary>
public sealed record PaperOption(byte CanonicalIndex, string Text);

/// <summary>
/// One question as delivered to the candidate: the stem text, its options and the per-candidate display order
/// (<see cref="OptionOrder"/> is a comma-separated list of canonical indices giving the shuffled presentation
/// sequence). No correctness data is ever included.
/// </summary>
public sealed record PaperItem(
    short SlotNo, QuestionType Type, byte OptionCount, string OptionOrder, long SubjectId,
    string Stem, IReadOnlyList<PaperOption> Options);

public sealed record SavedAnswer(short SlotNo, int SelectedMask, bool MarkedForReview, int ClientSeq);
public sealed record PaperResponse(
    long AttemptId, DateTimeOffset DeadlineUtc, DateTimeOffset ServerNowUtc,
    IReadOnlyList<PaperItem> Items, IReadOnlyList<SavedAnswer> Answers);

public sealed record AnswerEntry(short SlotNo, int SelectedMask, bool MarkedForReview, int ClientSeq);
public sealed record SaveAnswersRequest(IReadOnlyList<AnswerEntry> Entries);
public sealed record SaveResponse(int AckedSeq, DateTimeOffset ServerNowUtc);

public sealed record SubmitResponse(decimal TotalMarks, decimal Obtained, decimal Percent, int Outcome, bool AlreadyFinal);
