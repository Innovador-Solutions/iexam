# 07 — Question Distribution, Marking & Result Calculation

All arithmetic uses `decimal` (never floating point). Displayed values are rounded **half away from zero to
2 dp**; comparisons (pass/fail) use the **unrounded** value.

## 1. Question distribution (Semester-End weightage & difficulty)

### 1.1 Algorithm — Largest Remainder (Hamilton) with deterministic tie-breaks

```
allocate(total N, weights w_i summing to 100):
  q_i = N × w_i / 100                      -- exact decimal quota
  a_i = floor(q_i)
  r   = N − Σ a_i                          -- seats left (0 ≤ r < count)
  rank items by: remainder (q_i − a_i) desc,
                 then weight w_i desc,
                 then configured display order asc
  give +1 to the first r items
  -- items with w_i = 0 never receive seats
```
Applied twice: (1) total questions → subjects by subject weightage; (2) each subject's count → difficulty levels
by that subject's mix (or the overall mix if no subject mix — Q-08). Tie-break for difficulty uses higher
percentage first, then the *easier* level (conservative). The result is always exact: Σ = N.

### 1.2 Worked example (brief §9 table, N = 50)

| Subject | Weight | Quota | Floor | Remainder | Final |
|---------|--------|-------|-------|-----------|-------|
| Programming | 30 % | 15.0 | 15 | 0.0 | **15** |
| Database | 25 % | 12.5 | 12 | 0.5 (tie, order 2) | **13** |
| Networking | 20 % | 10.0 | 10 | 0.0 | **10** |
| Web Development | 25 % | 12.5 | 12 | 0.5 (tie, order 4) | **12** |
| Total | 100 % | 50 | 49 | r = 1 | **50** |

Programming 15 questions with mix Easy 20 / Medium 40 / Difficult 30 / Expert 10:
quotas 3, 6, 4.5, 1.5 → floors 3, 6, 4, 1 (= 14), r = 1, tie 0.5/0.5 → higher % (Difficult 30 %) wins →
**3 / 6 / 5 / 1**.

The editor shows quotas, final counts and the rounding explanation live, before submission.

### 1.3 Marks

- **Single weight (default, Q-07):** marks per question are set per rule bucket (subject × difficulty); the
  system proposes `TotalMarks / TotalQuestions` for all, or a difficulty multiplier scheme (e.g. E 1, M 1,
  D 1.5, X 2) scaled to `TotalMarks`.
- **Separate marks weightage:** per-subject marks `M_s = TotalMarks × marksPercent_s`. Per-question marks in
  the subject's buckets must multiply out **exactly** to `M_s` with 2-dp values. If impossible (e.g. 25 marks
  over 13 questions = 1.923…), submission is blocked and the editor proposes the nearest feasible
  alternatives (adjust counts, total marks, or bucket marks). **No hidden residue is ever distributed**,
  so every candidate's per-question marks are identical within a bucket.
- Validation on submit: `Σ bucket(count × marks) = TotalMarks`, per-subject totals match configured weights.

## 2. Question scoring

Notation: `m` = marks, `n` = negative marks (0 if negative marking disabled), `C` = correct option set,
`S` = selected set, `K = |C|`, `c = |S ∩ C|`, `w = |S \ C|`.

| Type | Unanswered (S = ∅) | Correct | Incorrect |
|------|--------------------|---------|-----------|
| True/False | 0 | `m` (S = C) | `−n` |
| Single correct | 0 | `m` (S = C) | `−n` |

**Multiple correct** — policy chosen per paper (`MultiAnswerPolicy`):

| Policy | Score (S ≠ ∅) |
|--------|---------------|
| `AllOrNothing` (default) | `m` if S = C, else `−n` |
| `PartialNoWrong` | if `w = 0`: `m × c / K`; else `−n` (any wrong option voids partial credit) |
| `PartialWithPenalty` | `m × (c − w) / K`, floored at `QuestionFloor` |

- `QuestionFloor` default **0** for partial policies (brief §26.4); Board may permit negative question scores
  (`−n` floor) explicitly.
- Partial credit *without* any penalty is deliberately not offered: selecting every option would earn full marks.
- Per-question score rounded to 2 dp only for display; totals summed unrounded.

## 3. Totals, subject results, outcome

```
Obtained  = max(TotalFloor, Σ question scores)            -- TotalFloor default 0
Percent   = Obtained / TotalMarks × 100
SubjectObtained_s, SubjectPercent_s computed the same way over that subject's slots

Outcome =
  ABSENT        if attendance Absent or attempt never started
  DISQUALIFIED  if attempt Terminated / attendance Disqualified
  PASS          if Percent ≥ PassingPercent
                   ∧ Obtained ≥ PassingMarks (if set; must be consistent with PassingPercent)
                   ∧ ∀ s with MinPassPercent_s : SubjectPercent_s ≥ MinPassPercent_s
  FAIL          otherwise
Grade = first GradeBand (ordered by MinPercent desc) with Percent ≥ MinPercent, if bands configured
ReleaseStatus = Released (Immediate policy) | Pending (Held policy)
```

Defaults come from Board settings → overridable per course/semester → per paper version (no hard-coded marks).

### Worked example
TotalMarks 100, PassingPercent 50, subject minimum 40 % on Database.
Obtained 58.5 → 58.50 %; Database subject 9/26 = 34.62 % → **FAIL** (subject rule), even though overall ≥ 50 %.

## 3b. Comprehensive examinations — overall aggregate passing (client rule, overrides §3)

For `Kind = Comprehensive` examinations (spanning multiple semesters), the outcome is decided **solely by the
overall aggregate**, overriding the subject-minimum and any per-semester pass rules in §3:

```
TotalMax      = Σ max marks over all included subjects
TotalObtained = Σ obtained marks
Percent       = TotalObtained / TotalMax × 100
Outcome       = PASS if Percent ≥ ComprehensivePassPercent (configured), else FAIL
```

No per-subject and no per-semester minimum is applied; a candidate is never auto-failed for one subject.
Subject-wise and semester-wise marks are still computed and stored for reporting and academic history, and a
PASS marks each included semester as passed for the prior-pass eligibility check. Semester-End and Modular
exams are unaffected and keep their configured criteria (including optional subject minimums). See
[doc 11 §7](11-enrollment-eligibility-and-comprehensive.md).

## 4. Grade bands (optional)

`res.GradeBand(SchemeId, Code, MinPercent, Label)`; a scheme is attached at Board, course or paper level.
Example: A+ ≥ 90, A ≥ 80, B ≥ 70, C ≥ 60, D ≥ 50, F < 50. Validation: contiguous, non-overlapping, includes 0.
Grade is informational; PASS/FAIL is always decided by the pass rules above.

## 5. Retakes

- `Examination.MaxAttempts` (default 1) and `RetakePolicy`: who may register a retake (failed/absent/any).
- Each retake is a new `ExamRegistration` with `AttemptNo = previous + 1` (usually in a later examination
  using the same/updated paper).
- `ResultSelectionPolicy` (Board/course setting): **Best** or **Latest** — used by transcripts/reports;
  every attempt's result is kept permanently.

## 6. Re-scoring & reopening

- Re-score (e.g. erroneous key found after the exam): Checker proposes a key correction on the *snapshot*
  question → Controller approves → all affected attempts re-scored → new `Result` revision (`IsCurrent` moves),
  old revision retained, notifications re-sent, full audit. The original snapshot hash plus a signed
  correction record preserves traceability.
- Reopen: see doc 05 §4.3; produces a new result revision after re-submission.

## 7. Result card

QuestPDF template: Board logo/name, institution, campus, photo (Board setting), student name/ID, course,
semester, exam title/date, total, obtained, percent, outcome, grade (if any), subject-wise table (Semester-End),
verification QR (signed token → public verification page shows only validity, name initials, outcome) and the
prominent statement:

> **"This is a system-generated result sheet and requires no signature."**

Stored in Blob (immutable, versioned per result revision), linked from `res.ResultCard`; SHA-256 recorded.
