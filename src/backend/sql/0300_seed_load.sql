-- Dev-only load-test data generator (Phase-2 spike). Creates one exam + N candidates + pre-generated papers
-- and items, set-based, using GENERATE_SERIES (SQL Server 2022, compat 160). Not applied in production.

CREATE OR ALTER PROCEDURE dlv.usp_SeedLoad
    @Candidates   int,
    @Questions    int,
    @PasswordHmac varbinary(32),
    @Cnic         varbinary(32),
    @DurationMinutes int = 90,
    @ExamId       bigint OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetime2(3) = SYSUTCDATETIME();

    INSERT dlv.LoadExams (PublicId, Title, DurationMinutes, WindowOpensUtc, LastStartUtc, WindowClosesUtc,
                          TotalQuestions, TotalMarks, PassPercent, GraceSeconds)
    VALUES (NEWID(), N'Load Test Exam', @DurationMinutes, DATEADD(MINUTE, -5, @now),
            DATEADD(HOUR, 24, @now), DATEADD(HOUR, 24, @now),
            @Questions, CAST(@Questions AS decimal(18,2)), 50, 5);
    SET @ExamId = CAST(SCOPE_IDENTITY() AS bigint);

    INSERT dlv.LoadCandidates (PublicId, ExamId, EnrollmentNo, Cnic, PasswordHmac, KeyVersion)
    SELECT NEWID(), @ExamId, CONCAT('C', value), @Cnic, @PasswordHmac, 1
    FROM GENERATE_SERIES(1, @Candidates);

    INSERT dlv.CandidatePapers (RegistrationId, GeneratedAtUtc, OrderHash)
    SELECT Id, @now, 0x00 FROM dlv.LoadCandidates WHERE ExamId = @ExamId;

    ;WITH q AS (SELECT CAST(value AS smallint) AS slot FROM GENERATE_SERIES(1, @Questions))
    INSERT dlv.CandidatePaperItems (CandidatePaperId, SlotNo, SnapshotQuestionId, SubjectId, Type,
                                    OptionCount, OptionOrder, Marks, NegativeMarks, CorrectMask)
    SELECT p.Id, q.slot, 0, 1, 1, 4, '0,1,2,3', 1.0, 0,
           POWER(2, ABS(CHECKSUM(NEWID())) % 4)      -- single-correct: one random canonical option of four
    FROM dlv.CandidatePapers p
    JOIN dlv.LoadCandidates c ON c.Id = p.RegistrationId AND c.ExamId = @ExamId
    CROSS JOIN q;

    SELECT @ExamId AS ExamId;
END
GO
