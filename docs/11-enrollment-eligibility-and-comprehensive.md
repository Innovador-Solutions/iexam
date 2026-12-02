# 11 — Course Enrollment, Matric Verification, Eligibility & Comprehensive Exams

Authoritative specification for the client's finalized business rules (2026-12-02). These **supersede** any
conflicting option in earlier docs. Where another doc conflicts, this document wins and that doc is annotated.

## 0. Two distinct registrations

The system models **two** separate student registrations; they must not be conflated.

| | Course Enrollment (NEW) | Exam Registration (existing) |
|---|---|---|
| What | A student is admitted to a course/diploma at an institution | A student is entered for a specific examination |
| Who creates | Institution Factotum | Institution Factotum |
| Prerequisite | Verified Matriculation (docs + OCR + manual approval) | An **active, approved** Course Enrollment + eligibility pass |
| Visible to | Reflected in the Board database and Board + Institution dashboards | Board + Institution dashboards |
| Entity | `reg.CourseEnrollment` + `reg.AcademicMasterRecord` | `reg.ExamRegistration` (doc 03 §5) |

A student may have at most one **active** enrollment per course version (configurable); exam registrations
are always made **against** an active enrollment.

---

## 1. Academic master record & Matriculation prerequisite

Every student carries an **academic master record** holding verified pre-admission qualifications. For v1 the
gating qualification is **Matriculation**.

`reg.AcademicMasterRecord` (one per student):
- `MatricExamDate` (the examination sitting date — the anchor for the 35.7-month rule), `MatricRollNo`,
  `MatricBoardName`, `MatricPassingYear`, `MatricTotalMarks`, `MatricObtainedMarks`, `MatricGrade`.
- `VerificationStatus` (Pending / Verified / Rejected), `VerifiedByUserId`, `VerifiedAtUtc`.
- These fields become authoritative only after **manual Factotum approval** (§2); OCR alone never sets them.

Enrollment **cannot be approved** until the academic master record is `Verified`.

---

## 2. Matriculation document OCR + manual verification workflow

**Confirmed: OCR extracts; the Factotum verifies and approves. OCR is never an approval mechanism.**

```mermaid
flowchart TD
  U1[Factotum uploads Matric Marksheet/Transcript] --> O1[System OCR -> extracted fields + per-field confidence]
  O1 --> U2[Factotum uploads Matric Pass Certificate]
  U2 --> O2[System OCR -> extracted fields + per-field confidence]
  O2 --> V[Verification screen:<br/>extracted values beside document image,<br/>low-confidence fields highlighted,<br/>cross-document discrepancies shown]
  V --> C{Factotum reviews}
  C -- corrects OCR mistakes --> V
  C -- resolves discrepancies --> V
  C -- approve --> A[Academic master record = Verified<br/>record Factotum ID + timestamp]
  A --> AR[Archive original documents + verified snapshot]
  AR --> E[Enrollment may be submitted/approved per workflow]
```

Mandatory controls (all enforced):
- **Both** documents (marksheet **and** pass certificate) uploaded before verification can complete.
- OCR extraction completed before the verification step opens.
- **Low-confidence fields highlighted** (per-field confidence from the extractor; threshold configurable).
- **Cross-document discrepancies** (e.g. marksheet name ≠ certificate name, differing roll no / year)
  surfaced on the screen.
- Factotum can **correct** any OCR field; the original OCR value and the corrected value are both retained
  and **audited** (actor + timestamp + before/after) via the standard audit log.
- Original document images **preserved** (never overwritten); archived after approval (moved to cold/locked
  storage, access restricted and logged).
- Verification records **Factotum ID and timestamp**.
- **Enrollment cannot be approved until manual verification is complete.**
- No external examination-board verification is required in the initial release.

### Data model (document pipeline)

```mermaid
erDiagram
  STUDENT ||--|| ACADEMIC_MASTER_RECORD : has
  COURSE_ENROLLMENT ||--o{ ENROLLMENT_DOCUMENT : requires
  ENROLLMENT_DOCUMENT ||--|| DOCUMENT_EXTRACTION : "OCR result"
  COURSE_ENROLLMENT ||--o| DOCUMENT_VERIFICATION : "verified by factotum"
  ACADEMIC_MASTER_RECORD ||--o{ ACADEMIC_FIELD_CORRECTION : "audited corrections"

  ENROLLMENT_DOCUMENT {
    bigint Id PK
    bigint EnrollmentId FK
    tinyint DocType "MatricMarksheet|MatricPassCertificate"
    bigint FileObjectId FK
    tinyint OcrStatus "Pending|Done|Failed"
    tinyint ArchiveStatus "Live|Archived"
    bigint UploadedBy
    datetime2 UploadedAtUtc
  }
  DOCUMENT_EXTRACTION {
    bigint Id PK
    bigint DocumentId FK
    nvarchar Provider "e.g. azure-doc-intelligence"
    nvarchar ModelVersion
    nvarchar FieldsJson "extracted name/value/confidence"
    nvarchar RawText
    decimal MinConfidence
    datetime2 ExtractedAtUtc
  }
  DOCUMENT_VERIFICATION {
    bigint EnrollmentId PK
    bigint VerifiedByUserId
    datetime2 VerifiedAtUtc
    nvarchar DiscrepancyNotes
    bit Approved
  }
```

`cfg.FileObject` (doc 03 §7) stores image metadata; binaries live in Blob (immutable, versioned; archived
copies under a WORM/cold tier). Uploads are type-sniffed, size-limited, re-encoded and malware-scanned per
doc 04 §8.

### OCR engine (pluggable)

An `IDocumentExtractor` abstraction isolates the engine. Primary candidate: **Azure AI Document Intelligence**
(runs in the Board's own Azure subscription, so student PII stays in-tenant). Alternative: on-prem OSS
(Tesseract/PaddleOCR). **Decision pending a trial on the client's sample certificates** (Q-OCR); the
interface, the verification workflow and the schema do not depend on which engine wins.

---

## 3. Course enrollment workflow & state machine

```mermaid
stateDiagram-v2
  [*] --> Draft: Factotum starts enrollment (student + course)
  Draft --> DocsPending: student record saved; awaiting matric docs
  DocsPending --> UnderVerification: both docs uploaded + OCR done
  UnderVerification --> DocsPending: returned for re-upload/correction
  UnderVerification --> Verified: Factotum approves academic master record
  Verified --> Submitted: Factotum submits enrollment
  Submitted --> Approved: enrollment approved per configured workflow
  Approved --> Active: enrollment active (student may be exam-registered)
  Active --> Completed: course completed
  Draft --> Withdrawn
  Submitted --> Rejected
  Approved --> Cancelled
```

`reg.CourseEnrollment`: `StudentId`, `InstitutionId`, `CampusId`, `CourseVersionId`, `EnrollmentNo`
(Board-generated, immutable), `EnrollmentDate`, `Status`, provenance. Tenant-owned (institution/campus),
under the same query-filter + RLS isolation as other `reg` tables. **Reflected in the Board database and
dashboards** on reaching `Approved`/`Active`.

---

## 4. Examination eligibility engine

When an examination is created/opened by a **Registrar or Controller** (whichever the Board has granted the
right — new permission `eligibility.generate`), the system generates an **eligibility list** for the exam's
scope (eligible courses/semesters/institutions/campuses). For every active-enrolled student in scope it
evaluates, in order:

1. **Matric verified** — academic master record `Verified`.
2. **Duration rule** (final-year / 6th-semester exams; configurable which exams it applies to): the
   **examination registration date** ≥ `MatricExamDate + MinMonths` (default **35.7**, §5).
3. **Prior-pass rule** — the student has a **PASS** for the required prior semester-end examinations.
   *Default:* all prior semesters (1..n−1) of the course must be passed; a Comprehensive exam that covered a
   semester counts as passing that semester. Configurable per course (`cfg` Academic Settings). *(Assumption
   A-ELIG-1, pending Board confirmation — flagged, not blocking.)*

Output: `Eligible` / `Not Eligible` with machine-readable `Reasons`. The duration-rule failure shows exactly:

> "Final Year Examination registration is not permitted because the minimum 35.7-month duration from
> Matriculation Examination Date has not been completed."

### Eligibility snapshot (immutable)

The evaluation is **persisted immutably** so later changes to examination dates can never retrospectively
change a decision (client's explicit requirement):

`reg.EligibilityEvaluation`:
`ExaminationId`, `StudentId`, `EnrollmentId`, `EvaluatedAtUtc`, **`RegistrationDateUsed`**,
**`MatricExamDateUsed`**, `MinMonthsRule`, **`ConventionVersion`**, `EarliestPermittedDate`,
`DurationRulePassed`, `PriorPassRulePassed`, `MatricVerifiedAtEval`, `Eligible`, `ReasonsJson`.

The exam-registration record links to the `EligibilityEvaluation` that authorized it; the registration date
used is pinned there.

---

## 5. The 35.7-month rule — calculation convention

> Configurable under **Board Academic Settings**, default **35.7 months**. Applied to the **examination
> registration date**, not the exam date. The exact decimal-month convention below is the proposed default and
> **must be approved by the Board before production** (client requirement); it is pinned per decision by a
> `ConventionVersion` string stored on every evaluation.

**Proposed convention `v1` (hybrid calendar+days):**
1. Split the configured value into whole months `W` and fraction `F` (35.7 → W=35, F=0.7).
2. `base = AddMonths(MatricExamDate, W)` using calendar month arithmetic; if the origin day overflows the
   target month, clamp to that month's last day.
3. `days = round(F × 30.436875)` where `30.436875 = 365.2425 / 12` (mean Gregorian month). For F=0.7 →
   `round(21.306) = 21` days.
4. `EarliestPermittedRegistrationDate = base + days`.
5. Eligible on the duration rule iff `RegistrationDate ≥ EarliestPermittedRegistrationDate`.

**Worked example:** MatricExamDate = 2021-04-15 → +35 months → 2024-03-15 → +21 days →
**2024-04-05** earliest registration date.

A documented alternative `v1-days` (pure days: `round(35.7 × 30.436875) = 1087` days → 2024-04-06) is retained
for the Board to choose; whichever is approved is recorded as the `ConventionVersion` and never changes an
existing evaluation. Date-only arithmetic in the Board's operating time zone (Asia/Karachi), evaluated at the
start of day. The engine is fully unit-tested against a table of fixtures including leap years and
month-end clamping.

---

## 6. Examination kinds: Semester-End vs Comprehensive

The Registrar can create an examination as either:
- **Semester-End** — one semester (existing).
- **Comprehensive** — spans **multiple semesters** of a course in a single examination.

`exam.Examination.Kind ∈ { SemesterEnd, Comprehensive }`. A new child `exam.ExaminationSemester`
(`ExaminationId`, `SemesterId`) lists the included semesters for a comprehensive exam (exactly one for
Semester-End).

**Subject inclusion:** each semester has 4–7 subjects. When building the paper, the **Exam Setter may include
or exclude any subject** of each included semester. This is the existing `exam.PaperSubject` set, now allowed
to span the semesters in `ExaminationSemester`; excluded subjects simply have no `PaperSubject` row.

---

## 7. Comprehensive examination — passing criteria (overall aggregate)

**Confirmed: overall aggregate passing. No per-subject and no per-semester pass requirement for
Comprehensive exams.**

```
Comprehensive result:
  TotalMax      = Σ subject max marks (all included subjects)
  TotalObtained = Σ subject obtained marks
  Percent       = TotalObtained / TotalMax × 100
  Outcome       = PASS if Percent ≥ ComprehensivePassPercent (configured), else FAIL
  Subject-wise (and semester-wise) marks are STILL computed and stored for reporting / academic history,
    but they never cause a FAIL on their own.
```

- No minimum-per-subject and no minimum-per-semester gate is applied to Comprehensive exams.
- A candidate is **never** auto-failed because of one subject's marks.
- Worked example (client's): 300/500 = 60% ≥ 50% ⇒ **PASS**, even though Programming scored 45/100.
- **This overrides** doc 07's subject-minimum logic **for Comprehensive exams only**. Semester-End and Modular
  exams keep their own separately configured criteria (including optional subject minimums).
- For the prior-pass eligibility check (§4), passing a Comprehensive exam marks **each included semester** as
  passed in the academic history.

---

## 8. Impacted components (client's implementation list → where handled)

| Component | Where |
|-----------|-------|
| Academic enrolment module | new `reg.CourseEnrollment`, workflow §3 |
| Student academic master record | `reg.AcademicMasterRecord` §1 |
| Matric document OCR module | `IDocumentExtractor`, `DocumentExtraction` §2 |
| Manual document verification workflow | §2 workflow + controls |
| Examination eligibility engine | §4 + snapshot |
| Final-Year registration validation | §4 duration rule + §5 convention, blocks registration |
| Comprehensive result calculation | §7 |
| Examination registration workflow | eligibility-gated (doc 05 updated) |
| Result calculation engine | doc 07 + §7 override |
| Database schema & relationships | §1–§7 ERDs; doc 03 updated |
| Board & institution dashboards | enrollment counts, eligibility stats (doc 01 §FR-RPT, doc 30-dash) |
| API validation & authorization | new permissions below; eligibility enforced server-side |
| Automated unit & integration tests | eligibility convention fixtures, comprehensive scoring, enrollment gate, OCR-correction audit |
| Acceptance criteria | doc 01 acceptance list extended |

### New permissions (added to the catalogue)

`enrollments.create`, `enrollments.submit`, `enrollments.approve`, `documents.upload`, `documents.verify`,
`academic.master.verify`, `eligibility.generate`, `eligibility.view`. Granted per Board policy — the
eligibility-list right is assignable to Registrar and/or Controller as the Board decides.

---

## 9. Open items flagged to the Board

| Id | Item | Default used | Needs |
|----|------|--------------|-------|
| Q-OCR | OCR engine (Azure Doc Intelligence vs on-prem OSS) | pluggable; trial on samples | the client's **sample certificates** |
| A-ELIG-1 | Prior-pass scope (all prior semesters vs immediate previous) | all prior semesters, configurable | Board confirmation |
| A-CONV-1 | Decimal-month convention (`v1` hybrid vs `v1-days`) | `v1` hybrid (§5) | **Board approval before production** |
| A-ENR-1 | One active enrollment per course version per student | enforced, configurable | Board confirmation |
