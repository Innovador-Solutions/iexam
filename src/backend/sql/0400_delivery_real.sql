-- iExam Phase-7 real delivery procedures. These replace the Phase-2 spike's LoadExam/LoadCandidate-based
-- start/submit with versions that read the real registration + examination + paper-version tables.
-- The generic autosave (dlv.usp_SaveAnswers) is reused unchanged. Idempotent (CREATE OR ALTER).

------------------------------------------------------------------------------------------------------------
-- Start (or resume) a real attempt. Enforces registration approval, attendance (when required) and the
-- examination window. The deadline is fixed server-side and capped at the window close.
------------------------------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dlv.usp_StartAttemptReal
    @RegistrationId bigint
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetimeoffset(3) = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);

    DECLARE @status tinyint, @duration int, @opens datetimeoffset(3), @lastStart datetimeoffset(3),
            @closes datetimeoffset(3), @requireAtt bit;
    SELECT @status = r.Status, @duration = pv.DurationMinutes,
           @opens = e.WindowOpensUtc, @lastStart = e.LastStartUtc, @closes = e.WindowClosesUtc,
           @requireAtt = e.RequireAttendance
    FROM reg.ExamRegistrations r
    JOIN exam.Examinations e ON e.Id = r.ExaminationId
    JOIN exam.ExamPaperVersions pv ON pv.Id = e.PaperVersionId
    WHERE r.Id = @RegistrationId;

    IF @status IS NULL BEGIN THROW 50101, 'REGISTRATION_NOT_FOUND', 1; END;
    IF @status <> 1 BEGIN THROW 50102, 'REGISTRATION_NOT_APPROVED', 1; END;

    DECLARE @paperId bigint = (SELECT Id FROM dlv.CandidatePapers WHERE RegistrationId = @RegistrationId);
    IF @paperId IS NULL BEGIN THROW 50103, 'PAPER_NOT_READY', 1; END;

    IF @requireAtt = 1 AND NOT EXISTS (SELECT 1 FROM reg.Attendance a WHERE a.RegistrationId = @RegistrationId AND a.Status = 1)
        BEGIN THROW 50104, 'ATTENDANCE_REQUIRED', 1; END;

    DECLARE @existingId bigint = (SELECT Id FROM dlv.Attempts WHERE RegistrationId = @RegistrationId AND Status = 0);
    IF @existingId IS NOT NULL
    BEGIN
        SELECT Id, PublicId, StartedAtUtc, DeadlineUtc, @now AS ServerNowUtc, CAST(1 AS bit) AS Resumed
        FROM dlv.Attempts WHERE Id = @existingId;
        RETURN;
    END;

    IF EXISTS (SELECT 1 FROM dlv.Attempts WHERE RegistrationId = @RegistrationId AND Status IN (1,2,3,4))
        BEGIN THROW 50105, 'ALREADY_ATTEMPTED', 1; END;

    IF @now < @opens OR @now > @lastStart BEGIN THROW 50106, 'OUTSIDE_START_WINDOW', 1; END;

    DECLARE @deadline datetimeoffset(3) = DATEADD(MINUTE, @duration, @now);
    IF @deadline > @closes SET @deadline = @closes;

    BEGIN TRY
        INSERT dlv.Attempts (PublicId, RegistrationId, CandidatePaperId, Status, StartedAtUtc, DeadlineUtc)
        OUTPUT inserted.Id, inserted.PublicId, inserted.StartedAtUtc, inserted.DeadlineUtc,
               @now AS ServerNowUtc, CAST(0 AS bit) AS Resumed
        VALUES (NEWID(), @RegistrationId, @paperId, 0, @now, @deadline);
    END TRY
    BEGIN CATCH
        IF ERROR_NUMBER() IN (2601, 2627)
            SELECT Id, PublicId, StartedAtUtc, DeadlineUtc, @now AS ServerNowUtc, CAST(1 AS bit) AS Resumed
            FROM dlv.Attempts WHERE RegistrationId = @RegistrationId AND Status = 0;
        ELSE THROW;
    END CATCH;
END
GO

------------------------------------------------------------------------------------------------------------
-- Submit + score a real attempt (AllOrNothing marking; richer policies arrive with the Results engine in
-- Phase 8). Idempotent: exactly one caller transitions InProgress -> Submitted.
------------------------------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dlv.usp_SubmitAttemptReal
    @AttemptId bigint,
    @Reason tinyint = 0
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetimeoffset(3) = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);
    DECLARE @newStatus tinyint = CASE WHEN @Reason = 1 THEN 2 ELSE 1 END;

    UPDATE dlv.Attempts SET Status = @newStatus, SubmittedAtUtc = @now, SubmitReason = @Reason
    WHERE Id = @AttemptId AND Status = 0;

    IF @@ROWCOUNT = 0
    BEGIN
        SELECT TotalMarks, Obtained, [Percent], CAST(Outcome AS int) AS Outcome, CAST(1 AS bit) AS AlreadyFinal
        FROM dlv.AttemptScores WHERE AttemptId = @AttemptId;
        RETURN;
    END;

    DECLARE @paperId bigint, @total decimal(18,2), @pass decimal(5,2);
    SELECT @paperId = a.CandidatePaperId, @total = pv.TotalMarks, @pass = pv.PassingPercent
    FROM dlv.Attempts a
    JOIN reg.ExamRegistrations r ON r.Id = a.RegistrationId
    JOIN exam.Examinations e ON e.Id = r.ExaminationId
    JOIN exam.ExamPaperVersions pv ON pv.Id = e.PaperVersionId
    WHERE a.Id = @AttemptId;

    DECLARE @obtained decimal(18,2);
    SELECT @obtained = ISNULL(SUM(
        CASE WHEN ca.SelectedMask IS NULL OR ca.SelectedMask = 0 THEN 0
             WHEN ca.SelectedMask = i.CorrectMask THEN i.Marks
             ELSE -i.NegativeMarks END), 0)
    FROM dlv.CandidatePaperItems i
    LEFT JOIN dlv.CandidateAnswers ca ON ca.AttemptId = @AttemptId AND ca.SlotNo = i.SlotNo
    WHERE i.CandidatePaperId = @paperId;

    IF @obtained < 0 SET @obtained = 0;
    DECLARE @percent decimal(9,4) = CASE WHEN @total = 0 THEN 0 ELSE (@obtained / @total) * 100 END;
    DECLARE @outcome tinyint = CASE WHEN @Reason = 2 THEN 3 WHEN @percent >= @pass THEN 0 ELSE 1 END;

    MERGE dlv.AttemptScores AS t
    USING (SELECT @AttemptId AS AttemptId) AS s ON t.AttemptId = s.AttemptId
    WHEN MATCHED THEN UPDATE SET TotalMarks=@total, Obtained=@obtained,
        [Percent]=CAST(@percent AS decimal(5,2)), Outcome=@outcome, ScoredAtUtc=@now
    WHEN NOT MATCHED THEN INSERT (AttemptId, TotalMarks, Obtained, [Percent], Outcome, ScoredAtUtc)
        VALUES (@AttemptId, @total, @obtained, CAST(@percent AS decimal(5,2)), @outcome, @now);

    UPDATE dlv.Attempts SET Status = 4 WHERE Id = @AttemptId;

    SELECT @total AS TotalMarks, @obtained AS Obtained, CAST(@percent AS decimal(5,2)) AS [Percent],
           CAST(@outcome AS int) AS Outcome, CAST(0 AS bit) AS AlreadyFinal;
END
GO

------------------------------------------------------------------------------------------------------------
-- Auto-submit sweeper for real attempts (Worker, every 15s).
------------------------------------------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE dlv.usp_SweepExpiredAttemptsReal
    @GraceSeconds int,
    @BatchSize int = 500
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now datetimeoffset(3) = TODATETIMEOFFSET(SYSUTCDATETIME(), 0);
    DECLARE @ids TABLE (Id bigint PRIMARY KEY);

    INSERT @ids (Id)
    SELECT TOP (@BatchSize) Id FROM dlv.Attempts WITH (READPAST, UPDLOCK)
    WHERE Status = 0 AND DATEADD(SECOND, @GraceSeconds, DeadlineUtc) < @now
    ORDER BY DeadlineUtc;

    DECLARE @id bigint;
    DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Id FROM @ids;
    OPEN c; FETCH NEXT FROM c INTO @id;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        EXEC dlv.usp_SubmitAttemptReal @AttemptId = @id, @Reason = 1;
        FETCH NEXT FROM c INTO @id;
    END;
    CLOSE c; DEALLOCATE c;

    SELECT COUNT(*) AS Swept FROM @ids;
END
GO
