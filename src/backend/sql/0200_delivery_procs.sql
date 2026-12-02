-- iExam delivery hot-path objects (Phase 2 spike). Idempotent: safe to re-run.
-- Autosave, start and submit are stored procedures so the 10k-candidate hot path is a single round-trip
-- each, with short transactions and a write-optimized upsert.

------------------------------------------------------------------------------------------------------------
-- Table-valued parameter for batched autosave.
------------------------------------------------------------------------------------------------------------
IF TYPE_ID(N'dlv.AnswerBatch') IS NULL
BEGIN
    CREATE TYPE dlv.AnswerBatch AS TABLE
    (
        SlotNo          smallint    NOT NULL,
        SelectedMask    int         NOT NULL,
        MarkedForReview bit         NOT NULL,
        ClientSeq       int         NOT NULL,
        PRIMARY KEY (SlotNo)
    );
END
GO

------------------------------------------------------------------------------------------------------------
-- Start (or resume) an attempt. Deadline is fixed here, server-side, and never recomputed on reconnect.
------------------------------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dlv.usp_StartAttempt
    @CandidateId bigint
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetimeoffset(3) = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);

    DECLARE @examId bigint, @duration int, @opens datetimeoffset(3), @lastStart datetimeoffset(3), @closes datetimeoffset(3);
    SELECT @examId = e.Id, @duration = e.DurationMinutes,
           @opens = e.WindowOpensUtc, @lastStart = e.LastStartUtc, @closes = e.WindowClosesUtc
    FROM dlv.LoadCandidates c
    JOIN dlv.LoadExams e ON e.Id = c.ExamId
    WHERE c.Id = @CandidateId;

    IF @examId IS NULL BEGIN THROW 50001, 'CANDIDATE_NOT_FOUND', 1; END;

    DECLARE @paperId bigint = (SELECT Id FROM dlv.CandidatePapers WHERE RegistrationId = @CandidateId);
    IF @paperId IS NULL BEGIN THROW 50002, 'PAPER_NOT_READY', 1; END;

    -- Resume an in-progress attempt (idempotent start).
    DECLARE @existingId bigint = (SELECT Id FROM dlv.Attempts WHERE RegistrationId = @CandidateId AND Status = 0);
    IF @existingId IS NOT NULL
    BEGIN
        SELECT Id, PublicId, StartedAtUtc, DeadlineUtc, @now AS ServerNowUtc, CAST(1 AS bit) AS Resumed
        FROM dlv.Attempts WHERE Id = @existingId;
        RETURN;
    END;

    IF EXISTS (SELECT 1 FROM dlv.Attempts WHERE RegistrationId = @CandidateId AND Status IN (1,2,3,4))
        BEGIN THROW 50003, 'ALREADY_ATTEMPTED', 1; END;

    IF @now < @opens OR @now > @lastStart BEGIN THROW 50004, 'OUTSIDE_START_WINDOW', 1; END;

    DECLARE @deadline datetimeoffset(3) = DATEADD(MINUTE, @duration, @now);
    IF @deadline > @closes SET @deadline = @closes;  -- never run past the global close

    BEGIN TRY
        INSERT dlv.Attempts (PublicId, RegistrationId, CandidatePaperId, Status, StartedAtUtc, DeadlineUtc)
        OUTPUT inserted.Id, inserted.PublicId, inserted.StartedAtUtc, inserted.DeadlineUtc,
               @now AS ServerNowUtc, CAST(0 AS bit) AS Resumed
        VALUES (NEWID(), @CandidateId, @paperId, 0, @now, @deadline);
    END TRY
    BEGIN CATCH
        -- Lost a race on the one-in-progress unique index: return the winner.
        IF ERROR_NUMBER() = 2601 OR ERROR_NUMBER() = 2627
        BEGIN
            SELECT Id, PublicId, StartedAtUtc, DeadlineUtc, @now AS ServerNowUtc, CAST(1 AS bit) AS Resumed
            FROM dlv.Attempts WHERE RegistrationId = @CandidateId AND Status = 0;
        END
        ELSE THROW;
    END CATCH;
END
GO

------------------------------------------------------------------------------------------------------------
-- Autosave: batched upsert guarded by a monotonic per-slot ClientSeq. ACK = rows committed.
-- SelectedMask is already canonical (the client/service maps display positions to canonical before calling).
------------------------------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dlv.usp_SaveAnswers
    @AttemptId bigint,
    @GraceSeconds int,
    @Entries dlv.AnswerBatch READONLY
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetimeoffset(3) = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);
    DECLARE @status tinyint, @deadline datetimeoffset(3);

    SELECT @status = Status, @deadline = DeadlineUtc FROM dlv.Attempts WHERE Id = @AttemptId;
    IF @status IS NULL BEGIN THROW 50010, 'ATTEMPT_NOT_FOUND', 1; END;
    IF @status <> 0 BEGIN THROW 50011, 'ATTEMPT_NOT_IN_PROGRESS', 1; END;
    IF @now > DATEADD(SECOND, @GraceSeconds, @deadline) BEGIN THROW 50012, 'ATTEMPT_DEADLINE_PASSED', 1; END;

    MERGE dlv.CandidateAnswers WITH (HOLDLOCK) AS t
    USING @Entries AS s ON t.AttemptId = @AttemptId AND t.SlotNo = s.SlotNo
    WHEN MATCHED AND s.ClientSeq > t.ClientSeq THEN
        UPDATE SET SelectedMask = s.SelectedMask, MarkedForReview = s.MarkedForReview,
                   ClientSeq = s.ClientSeq, SavedAtUtc = @now
    WHEN NOT MATCHED BY TARGET THEN
        INSERT (AttemptId, SlotNo, SelectedMask, MarkedForReview, ClientSeq, SavedAtUtc)
        VALUES (@AttemptId, s.SlotNo, s.SelectedMask, s.MarkedForReview, s.ClientSeq, @now);

    SELECT ISNULL(MAX(ClientSeq), 0) AS AckedSeq, @now AS ServerNowUtc FROM @Entries;
END
GO

------------------------------------------------------------------------------------------------------------
-- Submit + score (AllOrNothing marking for the spike; richer policies arrive in Phase 8). Idempotent:
-- exactly one caller transitions InProgress -> Submitted; others get the existing score.
------------------------------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dlv.usp_SubmitAttempt
    @AttemptId bigint,
    @Reason tinyint = 0            -- 0 Candidate, 1 Timeout, 2 Disqualified, 3 AdminClose
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetimeoffset(3) = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);
    DECLARE @newStatus tinyint = CASE WHEN @Reason = 1 THEN 2 ELSE 1 END;

    UPDATE dlv.Attempts
        SET Status = @newStatus, SubmittedAtUtc = @now, SubmitReason = @Reason
    WHERE Id = @AttemptId AND Status = 0;

    IF @@ROWCOUNT = 0
    BEGIN
        -- Already final: return the existing score (idempotent).
        SELECT TotalMarks, Obtained, [Percent], Outcome, CAST(1 AS bit) AS AlreadyFinal
        FROM dlv.AttemptScores WHERE AttemptId = @AttemptId;
        RETURN;
    END;

    DECLARE @paperId bigint, @total decimal(18,2), @pass decimal(5,2);
    SELECT @paperId = a.CandidatePaperId, @total = e.TotalMarks, @pass = e.PassPercent
    FROM dlv.Attempts a
    JOIN dlv.LoadCandidates c ON c.Id = a.RegistrationId
    JOIN dlv.LoadExams e ON e.Id = c.ExamId
    WHERE a.Id = @AttemptId;

    DECLARE @obtained decimal(18,2);
    SELECT @obtained = ISNULL(SUM(
        CASE
            WHEN ca.SelectedMask IS NULL OR ca.SelectedMask = 0 THEN 0
            WHEN ca.SelectedMask = i.CorrectMask THEN i.Marks
            ELSE -i.NegativeMarks
        END), 0)
    FROM dlv.CandidatePaperItems i
    LEFT JOIN dlv.CandidateAnswers ca ON ca.AttemptId = @AttemptId AND ca.SlotNo = i.SlotNo
    WHERE i.CandidatePaperId = @paperId;

    IF @obtained < 0 SET @obtained = 0;                      -- total floor at 0
    DECLARE @percent decimal(9,4) = CASE WHEN @total = 0 THEN 0 ELSE (@obtained / @total) * 100 END;
    DECLARE @outcome tinyint = CASE
        WHEN @Reason = 2 THEN 3                                -- Disqualified
        WHEN @percent >= @pass THEN 0                         -- Pass
        ELSE 1 END;                                           -- Fail

    MERGE dlv.AttemptScores AS t
    USING (SELECT @AttemptId AS AttemptId) AS s ON t.AttemptId = s.AttemptId
    WHEN MATCHED THEN UPDATE SET TotalMarks=@total, Obtained=@obtained,
        [Percent]=CAST(@percent AS decimal(5,2)), Outcome=@outcome, ScoredAtUtc=@now
    WHEN NOT MATCHED THEN INSERT (AttemptId, TotalMarks, Obtained, [Percent], Outcome, ScoredAtUtc)
        VALUES (@AttemptId, @total, @obtained, CAST(@percent AS decimal(5,2)), @outcome, @now);

    UPDATE dlv.Attempts SET Status = 4 WHERE Id = @AttemptId;  -- Scored

    SELECT @total AS TotalMarks, @obtained AS Obtained, CAST(@percent AS decimal(5,2)) AS [Percent],
           CAST(@outcome AS int) AS Outcome, CAST(0 AS bit) AS AlreadyFinal;
END
GO

------------------------------------------------------------------------------------------------------------
-- Auto-submit sweeper: finalize a batch of expired, still-in-progress attempts (called by the Worker).
------------------------------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dlv.usp_SweepExpiredAttempts
    @GraceSeconds int,
    @BatchSize int = 500
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetimeoffset(3) = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);
    DECLARE @ids TABLE (Id bigint PRIMARY KEY);

    INSERT @ids (Id)
    SELECT TOP (@BatchSize) Id
    FROM dlv.Attempts WITH (READPAST, UPDLOCK)
    WHERE Status = 0 AND DATEADD(SECOND, @GraceSeconds, DeadlineUtc) < @now
    ORDER BY DeadlineUtc;

    DECLARE @id bigint;
    DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Id FROM @ids;
    OPEN c; FETCH NEXT FROM c INTO @id;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        EXEC dlv.usp_SubmitAttempt @AttemptId = @id, @Reason = 1;  -- Timeout
        FETCH NEXT FROM c INTO @id;
    END;
    CLOSE c; DEALLOCATE c;

    SELECT COUNT(*) AS Swept FROM @ids;
END
GO
