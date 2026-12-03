# 03 — Data Model & ERD

## 1. Conventions

- One SQL Server database `iexam`; module schemas: `sec, org, acad, qb, exam, reg, dlv, res, ntf, aud, cfg`.
- Every table: `Id BIGINT IDENTITY` (clustered PK), `PublicId UNIQUEIDENTIFIER NOT NULL UNIQUE DEFAULT NEWID()`
  (only identifier exposed by APIs) — except pure join/child tables keyed by parents.
- Aggregate roots: `RowVersion rowversion`, `CreatedAtUtc`, `CreatedBy`, `ModifiedAtUtc`, `ModifiedBy`.
- Tenant-owned rows carry `InstitutionId` (and `CampusId` where relevant) **denormalized** onto the row for
  filtering and Row-Level Security, even if derivable via a parent.
- Soft delete (`IsDeleted`) only for master data; transactional/exam/result data is never deleted by the app.
- Status columns are `TINYINT` mapped to C# enums, with `CHECK` constraints.
- Text = `NVARCHAR` (Unicode). Monetary/marks = `DECIMAL(9,2)`; percentages `DECIMAL(5,2)`.
- Large binaries in Blob storage; DB stores `FileObjects` metadata (path, hash, size, content type).

## 2. ERD — Organization, Identity & Authorization

```mermaid
erDiagram
  BOARD ||--o{ INSTITUTION : registers
  INSTITUTION ||--o{ CAMPUS : has
  CAMPUS |o--o{ EXAM_CENTER : "may host"
  INSTITUTION ||--o{ TENANT_SETTING : configures
  USER ||--o{ USER_ROLE_ASSIGNMENT : holds
  ROLE ||--o{ USER_ROLE_ASSIGNMENT : granted
  ROLE ||--o{ ROLE_PERMISSION : includes
  PERMISSION ||--o{ ROLE_PERMISSION : in
  INSTITUTION |o--o{ USER : "home tenant (null = Board)"
  USER ||--o{ USER_SESSION : opens
  USER ||--o{ USER_MFA_FACTOR : enrolls
  PLATFORM_ADMIN ||--o{ PLATFORM_ADMIN_SESSION : opens
  PLATFORM_ADMIN ||--o{ PLATFORM_ADMIN_MFA_FACTOR : enrolls

  INSTITUTION {
    bigint Id PK
    uuid PublicId
    nvarchar Code UK
    nvarchar Name
    tinyint Status
  }
  CAMPUS {
    bigint Id PK
    bigint InstitutionId FK
    nvarchar Code
    nvarchar Name
    tinyint Status
  }
  EXAM_CENTER {
    bigint Id PK
    bigint CampusId FK "nullable"
    nvarchar Code UK
    int Capacity
  }
  USER {
    bigint Id PK
    bigint InstitutionId FK "nullable"
    nvarchar UserName UK
    nvarchar Email
    tinyint Status
    bit MfaRequired
  }
  ROLE {
    bigint Id PK
    nvarchar Code UK
    nvarchar Name
    tinyint RoleLevel "Board|Institution"
    bit IsSystem
  }
  PERMISSION {
    bigint Id PK
    nvarchar Code UK "e.g. registrations.approve"
    nvarchar Module
  }
  USER_ROLE_ASSIGNMENT {
    bigint Id PK
    bigint UserId FK
    bigint RoleId FK
    tinyint ScopeType
    bigint ScopeId "nullable"
    datetime2 ValidFrom
    datetime2 ValidTo
  }
  PLATFORM_ADMIN {
    bigint Id PK
    nvarchar UserName UK
    tinyint Status
    bit IsBreakGlass
  }
```

`ScopeType` ∈ {Board, Institution, Campus, Course, Semester, Subject, ExamPaper, Examination, ExamCenter}.
`Designation` is a lookup on `USER` (display/HR) and can be referenced by assignment templates.

## 3. ERD — Academic structure & Question bank

```mermaid
erDiagram
  COURSE ||--o{ COURSE_VERSION : versions
  COURSE_VERSION ||--o{ SEMESTER : "1..N (configurable)"
  SEMESTER ||--o{ SEMESTER_SUBJECT : contains
  SUBJECT ||--o{ SEMESTER_SUBJECT : "reused in"
  SUBJECT ||--o{ TOPIC : has
  TOPIC ||--o{ TOPIC : subtopics
  SUBJECT ||--o{ QUESTION : "bank of"
  QUESTION ||--o{ QUESTION_VERSION : versions
  QUESTION_VERSION ||--o{ QUESTION_OPTION : has
  QUESTION_VERSION }o--o{ TAG : tagged
  QUESTION_VERSION ||--o{ QUESTION_REVIEW : reviewed
  IMPORT_JOB ||--o{ IMPORT_ROW_ERROR : reports
  IMPORT_JOB ||--o{ QUESTION_VERSION : created

  COURSE {
    bigint Id PK
    nvarchar Code UK
    nvarchar Title
    tinyint QualificationType
    tinyint Status
  }
  COURSE_VERSION {
    bigint Id PK
    bigint CourseId FK
    int VersionNo
    date EffectiveFrom
    int SemesterCount
    tinyint Status
  }
  SEMESTER {
    bigint Id PK
    bigint CourseVersionId FK
    int Number
    nvarchar Title
    decimal PassingPercent
  }
  SUBJECT {
    bigint Id PK
    nvarchar Code UK
    nvarchar Title
    decimal MaxMarks
    decimal PassingMarks
    tinyint DefaultDifficulty
  }
  SEMESTER_SUBJECT {
    bigint SemesterId PK
    bigint SubjectId PK
    decimal Weightage
    bit IsExamEligible
  }
  QUESTION {
    bigint Id PK
    nvarchar Code UK
    bigint SubjectId FK
    bigint CurrentVersionId FK
    tinyint Status
  }
  QUESTION_VERSION {
    bigint Id PK
    bigint QuestionId FK
    int VersionNo
    tinyint Type "TF|Single|Multi"
    nvarchar Text
    bigint ImageFileId
    tinyint Difficulty
    decimal Marks
    decimal NegativeMarks
    bigint TopicId
    bit LockOptionOrder
    tinyint Status
    varbinary ContentHash
  }
  QUESTION_OPTION {
    bigint Id PK
    bigint QuestionVersionId FK
    tinyint Label "A-E"
    nvarchar Text
    bigint ImageFileId
    bit IsCorrect
  }
```

- A question's **content is immutable per version**; edits create a new `QUESTION_VERSION` (statuses Draft →
  Submitted → Checked → Approved / Rejected → Archived).
- True/False is stored as two options (True, False) so all three types share one evaluation model.
- `IsCorrect` is only readable by Setter/Checker policies; it is never mapped into any ExamApi DTO.
- `Difficulty` references `acad.DifficultyLevels` (configurable; seeded Easy/Medium/Difficult/Expert).
- `ContentHash` (SHA-256 of normalized text+options) drives duplicate detection on import.

## 4. ERD — Examination papers, schedules & snapshots

```mermaid
erDiagram
  EXAM_PAPER ||--o{ EXAM_PAPER_VERSION : versions
  EXAM_PAPER_VERSION ||--o{ PAPER_SUBJECT : includes
  EXAM_PAPER_VERSION ||--o{ PAPER_RULE : "selection buckets"
  EXAM_PAPER_VERSION ||--o{ PAPER_FIXED_QUESTION : "fixed mode"
  EXAM_PAPER_VERSION ||--o{ PAPER_APPROVAL : "workflow history"
  EXAM_PAPER_VERSION ||--o| PAPER_SNAPSHOT : "frozen at approval"
  PAPER_SNAPSHOT ||--o{ SNAPSHOT_QUESTION : contains
  SNAPSHOT_QUESTION ||--o{ SNAPSHOT_OPTION : has
  EXAMINATION }o--|| EXAM_PAPER_VERSION : delivers
  EXAMINATION ||--o{ EXAMINATION_ELIGIBILITY : "institutions / campuses"
  EXAMINATION ||--o{ SITTING : "runs in"
  SITTING }o--|| EXAM_CENTER : at

  EXAM_PAPER {
    bigint Id PK
    nvarchar Code UK
    tinyint ExamType "Modular|SemesterEnd"
    bigint CourseVersionId
    bigint SemesterId
  }
  EXAM_PAPER_VERSION {
    bigint Id PK
    bigint ExamPaperId FK
    int VersionNo
    tinyint Status
    tinyint PaperMode "Fixed|Pool"
    int TotalQuestions
    decimal TotalMarks
    decimal PassingPercent
    int DurationMinutes
    tinyint MultiAnswerPolicy
    bit NegativeMarking
    tinyint OrderingMode
    bit ShuffleOptions
    bit AllowBackNavigation
    bigint SetterUserId
    bigint CheckerUserId
  }
  PAPER_SUBJECT {
    bigint PaperVersionId PK
    bigint SubjectId PK
    decimal QuestionPercent
    decimal MarksPercent
    decimal MinPassPercent "nullable"
    int DisplayOrder
  }
  PAPER_RULE {
    bigint Id PK
    bigint PaperVersionId FK
    bigint SubjectId
    tinyint Difficulty
    bigint TopicId "nullable"
    int QuestionCount
    decimal MarksPerQuestion
    decimal NegativeMarksPerQuestion
  }
  PAPER_SNAPSHOT {
    bigint Id PK
    bigint PaperVersionId FK, UK
    datetime2 FrozenAtUtc
    varbinary SnapshotHash
    int PoolSize
  }
  SNAPSHOT_QUESTION {
    bigint Id PK
    bigint SnapshotId FK
    bigint QuestionVersionId
    bigint RuleId
    tinyint Type
    nvarchar Text
    decimal Marks
    decimal NegativeMarks
    bit LockOptionOrder
  }
  SNAPSHOT_OPTION {
    bigint Id PK
    bigint SnapshotQuestionId FK
    tinyint CanonicalIndex
    nvarchar Text
    bit IsCorrect
  }
  EXAMINATION {
    bigint Id PK
    nvarchar Code UK
    bigint PaperVersionId FK
    tinyint Status
    datetime2 RegistrationOpensUtc
    datetime2 RegistrationClosesUtc
    datetime2 WindowOpensUtc
    datetime2 LastStartUtc
    datetime2 WindowClosesUtc
    bit RequireAttendance
    tinyint ResultReleasePolicy
    int MaxAttempts
  }
  SITTING {
    bigint Id PK
    bigint ExaminationId FK
    bigint ExamCenterId FK
    datetime2 StartsUtc
    datetime2 LastStartUtc
    int Capacity
    bigint SetByUserId
  }
```

- **`EXAM_CENTER` = venue.** A venue may be a campus (`CampusId` set) or a separately hired hall
  (`CampusId` NULL). Venues are a reusable catalogue, created once and chosen per examination. Venues are
  Board/Registrar-managed master data, not tenant-owned.
- **`SITTING` = a venue's exam time inside the examination's ≤24 h lifetime.** `StartsUtc`/`LastStartUtc`
  for each venue are set by the **Exam Controller or Assistant** (not fixed globally), constrained to the
  examination window. A student may begin any time between the venue's `StartsUtc` and `LastStartUtc`; the
  **duration starts when the student clicks Start**, not at `StartsUtc` (doc 06 §4).
- **Snapshot** copies the full text, options, correctness and marks of every question that the paper can use
  (all pool questions for Pool mode; the fixed list for Fixed mode). Bank edits never affect it.
- `SnapshotHash` (SHA-256 over canonical JSON) is recorded in the approval audit entry; tamper-evident.
- Changing an approved version is impossible; "edit" clones it to a new Draft version and revokes the
  approval (doc 05).

## 5. ERD — Students, registration, credentials, admit cards, attendance

```mermaid
erDiagram
  STUDENT ||--o{ STUDENT_PHOTO : has
  STUDENT ||--o{ STUDENT_ENROLLMENT : "enrolled in"
  STUDENT ||--o{ EXAM_REGISTRATION : "registered for"
  REGISTRATION_BATCH ||--o{ EXAM_REGISTRATION : groups
  EXAMINATION ||--o{ EXAM_REGISTRATION : has
  EXAM_REGISTRATION ||--o{ REGISTRATION_STATUS_HISTORY : history
  EXAM_REGISTRATION ||--o{ EXAM_CREDENTIAL : "issued (latest active)"
  EXAM_REGISTRATION ||--o{ ADMIT_CARD : "generated (versions)"
  ADMIT_CARD ||--|| QR_TOKEN : carries
  EXAM_REGISTRATION ||--o| ATTENDANCE : marked
  ATTENDANCE ||--o{ ATTENDANCE_EVENT : log

  STUDENT {
    bigint Id PK
    nvarchar StudentNo UK "Board ID"
    bigint InstitutionId
    bigint CampusId
    nvarchar FullName
    nvarchar FatherName
    date DateOfBirth
    varbinary NationalIdHash UK "keyed HMAC"
    varbinary NationalIdEnc
    nvarchar Email
    nvarchar Mobile
    tinyint Status
  }
  STUDENT_ENROLLMENT {
    bigint Id PK
    bigint StudentId FK
    bigint CourseVersionId
    bigint CurrentSemesterId
    date EnrolledOn
    tinyint Status
  }
  REGISTRATION_BATCH {
    bigint Id PK
    bigint ExaminationId
    bigint InstitutionId
    bigint CampusId
    tinyint Status
    bigint SubmittedBy
    datetime2 SubmittedAtUtc
  }
  EXAM_REGISTRATION {
    bigint Id PK
    bigint ExaminationId FK
    bigint StudentId FK
    bigint InstitutionId
    bigint CampusId
    int AttemptNo
    bigint SittingId
    tinyint Status
    bigint ApprovedBy
    datetime2 ApprovedAtUtc
    nvarchar RejectionReason
  }
  EXAM_CREDENTIAL {
    bigint Id PK
    bigint RegistrationId FK
    varbinary SecretHmac
    varbinary SecretEnc "destroyed at close"
    int KeyVersion
    datetime2 ExpiresUtc
    tinyint Status
    int FailedAttempts
  }
  ADMIT_CARD {
    bigint Id PK
    bigint RegistrationId FK
    int Version
    bigint PdfFileId
    tinyint Status
  }
  QR_TOKEN {
    bigint Id PK
    bigint AdmitCardId FK
    varbinary TokenHash UK
    tinyint Status
  }
  ATTENDANCE {
    bigint RegistrationId PK
    bigint ExamCenterId
    tinyint Status
    datetime2 MarkedAtUtc
    bigint MarkedBy
    tinyint Method "QR|Manual"
    nvarchar Reason
    nvarchar DeviceId
  }
```

Unique constraints: `EXAM_REGISTRATION (ExaminationId, StudentId, AttemptNo)`; filtered unique index
"one active registration per student per examination"; `ATTENDANCE` PK on `RegistrationId` makes duplicate
attendance impossible at the database level.

## 6. ERD — Delivery, results, notifications, audit

```mermaid
erDiagram
  EXAM_REGISTRATION ||--o| CANDIDATE_PAPER : "generated for"
  CANDIDATE_PAPER ||--o{ CANDIDATE_PAPER_ITEM : "slots 1..N"
  EXAM_REGISTRATION ||--o{ ATTEMPT : "attempts"
  ATTEMPT ||--o{ CANDIDATE_ANSWER : "current answers (1 per slot)"
  ATTEMPT ||--o{ ANSWER_EVENT : "append-only history"
  ATTEMPT ||--o{ EXAM_SESSION : "device sessions"
  ATTEMPT ||--o{ TIME_EXTENSION : granted
  ATTEMPT ||--o{ EXAM_INCIDENT : "incidents"
  ATTEMPT ||--o{ ATTEMPT_STATUS_HISTORY : history
  ATTEMPT ||--o| RESULT : "scored (1 active)"
  RESULT ||--o{ SUBJECT_RESULT : "per subject"
  RESULT ||--o{ RESULT_CARD : "PDF versions"
  RESULT ||--o{ OUTBOUND_MESSAGE : "notifies"
  OUTBOUND_MESSAGE ||--o{ DELIVERY_ATTEMPT : tries

  CANDIDATE_PAPER {
    bigint Id PK
    bigint RegistrationId FK, UK
    bigint SnapshotId
    datetime2 GeneratedAtUtc
    varbinary OrderHash
  }
  CANDIDATE_PAPER_ITEM {
    bigint CandidatePaperId PK
    smallint SlotNo PK
    bigint SnapshotQuestionId
    varchar OptionOrder "e.g. 3,1,4,2"
    decimal Marks
    decimal NegativeMarks
    bigint SubjectId
  }
  ATTEMPT {
    bigint Id PK
    bigint RegistrationId FK
    tinyint Status
    datetime2 StartedAtUtc
    datetime2 DeadlineUtc
    datetime2 SubmittedAtUtc
    tinyint SubmitReason
    rowversion RowVersion
  }
  CANDIDATE_ANSWER {
    bigint AttemptId PK
    smallint SlotNo PK
    tinyint SelectedMask "canonical option bits"
    bit MarkedForReview
    int ClientSeq
    datetime2 SavedAtUtc
  }
  ANSWER_EVENT {
    bigint Id PK
    bigint AttemptId
    smallint SlotNo
    tinyint SelectedMask
    int ClientSeq
    datetime2 ServerAtUtc
    bigint SessionId
  }
  EXAM_SESSION {
    bigint Id PK
    bigint AttemptId FK
    varbinary TokenHash UK
    tinyint Status "Active|Superseded|Ended"
    nvarchar Ip
    nvarchar UserAgent
    datetime2 LastSeenUtc
  }
  RESULT {
    bigint Id PK
    bigint AttemptId FK
    bigint RegistrationId
    bigint InstitutionId
    decimal TotalMarks
    decimal Obtained
    decimal Percent
    tinyint Outcome "PASS|FAIL|ABSENT|DISQ|WITHHELD"
    nvarchar Grade
    tinyint ReleaseStatus
    int Revision
    bit IsCurrent
  }
  SUBJECT_RESULT {
    bigint ResultId PK
    bigint SubjectId PK
    decimal Total
    decimal Obtained
    decimal Percent
    bit Passed
  }
  OUTBOUND_MESSAGE {
    bigint Id PK
    tinyint Channel "Email|WhatsApp"
    nvarchar TemplateCode
    nvarchar Recipient
    tinyint Status
    int Attempts
    datetime2 NextAttemptUtc
    nvarchar ProviderMessageId
  }
```

Uniqueness that enforces correctness:
- `ATTEMPT`: filtered unique index — at most one attempt with status `InProgress` per registration.
- `RESULT`: filtered unique index `(AttemptId) WHERE IsCurrent = 1` → **no duplicate results**.
- `CANDIDATE_ANSWER` PK `(AttemptId, SlotNo)` → one current answer per slot; `ClientSeq` guards ordering.
- `CANDIDATE_PAPER` unique on `RegistrationId` → a paper is generated once.

## 7. Supporting tables

`aud.AuditLog` (monthly partitioned, append-only), `aud.SecurityEvent`, `cfg.SystemSetting`,
`cfg.TenantSetting`, `cfg.OutboxMessage`, `cfg.IdempotencyKey`, `cfg.FileObject`, `ntf.Template`,
`res.GradeBand`, `exam.DifficultyLevel`, `qb.Tag`, `qb.QuestionTag`, `qb.ImportJob`, `qb.ImportRowError`,
`reg.StudentImportJob`, `dlv.ExamIncident`, `dlv.TimeExtension`.

## 7b. Enrollment, academic master, OCR & eligibility (client rules — doc 11)

New tables (full ERDs and rules in [doc 11](11-enrollment-eligibility-and-comprehensive.md)):

| Table | Purpose |
|-------|---------|
| `reg.CourseEnrollment` | Student↔course admission at an institution (the new "enrollment" registration); tenant-owned; reflected in Board DB/dashboards |
| `reg.AcademicMasterRecord` | Verified pre-admission qualifications; **`MatricExamDate`** (anchor for the 35.7-month rule), roll no, board, year, marks, grade, verification status |
| `reg.EnrollmentDocument` | Uploaded Matric marksheet / pass certificate; OCR + archive status |
| `reg.DocumentExtraction` | OCR output: extracted fields + per-field confidence + raw text + provider/version |
| `reg.DocumentVerification` | Factotum manual verification (approved, verifier id, timestamp, discrepancy notes) |
| `reg.EligibilityEvaluation` | **Immutable** eligibility snapshot per (exam, student): registration date & matric date **used**, rule months, convention version, earliest permitted date, per-rule outcomes, reasons |

Examination changes (doc 11 §6): `exam.Examination.Kind ∈ {SemesterEnd, Comprehensive}` and a child
`exam.ExaminationSemester(ExaminationId, SemesterId)` listing included semesters (one for Semester-End, many
for Comprehensive). Subject include/exclude remains `exam.PaperSubject`, now allowed to span those semesters.
Comprehensive results use overall-aggregate passing (doc 11 §7) while still storing subject/semester marks.

`EXAM_REGISTRATION` gains `CourseEnrollmentId` (FK) and `EligibilityEvaluationId` (FK), binding each exam
registration to an active enrollment and to the eligibility decision that authorized it.

## 8. Mapping to the entity list in the brief (§36)

| Brief entity | Implemented as |
|--------------|----------------|
| Tenants / Board | `org.Board` (single row), `org.Institution` (tenant) |
| Users, Roles, Permissions, RolePermissions, UserRoles | `sec.*` (UserRoles = `UserRoleAssignment` with scope) |
| Courses, CourseVersions, Semesters, Subjects, CourseSubjects | `acad.*` (CourseSubjects = `SemesterSubject`) |
| QuestionBanks, Questions, QuestionOptions, QuestionAnswers, QuestionTags | Bank = subject-scoped view; `qb.Question`, `QuestionVersion`, `QuestionOption` (`IsCorrect` = answer), `QuestionTag` |
| ExaminationSchedules, Examinations | `exam.Examination` (+ `Sitting`); paper definition = `ExamPaper`/`ExamPaperVersion` |
| ExaminationSubjects, ExaminationQuestionRules, ExaminationApprovals | `PaperSubject`, `PaperRule`, `PaperApproval` |
| ExaminationCandidates, StudentRegistrations, RegistrationApprovals | `reg.ExamRegistration`, `RegistrationBatch`, `RegistrationStatusHistory` |
| Students, StudentPhotos | `reg.Student`, `StudentPhoto`, `StudentEnrollment` |
| AdmitCards, QRTokens, Attendance | `reg.AdmitCard`, `QrToken`, `Attendance`, `AttendanceEvent` |
| ExaminationAttempts, CandidateQuestionAssignments, CandidateAnswerOptions, CandidateAnswers, ExaminationSubmissions | `dlv.Attempt`, `CandidatePaper`/`CandidatePaperItem` (option order stored inline), `CandidateAnswer`, `AnswerEvent`; submission is an Attempt state + history row |
| Results, SubjectResults, ResultCards | `res.*` |
| EmailNotifications | `ntf.OutboundMessage` (Email + WhatsApp) |
| AuditLogs, ExaminationIncidents, SystemSettings, TenantSettings, ImportJobs, ImportErrors | as named |

## 9. Indexing highlights (hot paths)

| Query | Index |
|-------|-------|
| Candidate login by StudentNo + active registration in open window | `reg.Student(StudentNo)` unique; `reg.ExamRegistration(StudentId, Status) INCLUDE(ExaminationId, SittingId)` |
| Load paper for attempt | clustered `(CandidatePaperId, SlotNo)` |
| Autosave upsert | clustered PK `(AttemptId, SlotNo)` |
| Auto-submit sweeper | filtered `dlv.Attempt(DeadlineUtc) WHERE Status = InProgress` |
| Tenant lists | `(InstitutionId, CampusId, Status)` leading columns on tenant tables |
| Results reports | `res.Result(ExaminationId, InstitutionId, Outcome) WHERE IsCurrent = 1` |
