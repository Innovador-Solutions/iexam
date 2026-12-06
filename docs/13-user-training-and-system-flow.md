# 13 — User Training & End-to-End System Flow

This guide trains operators on **how the iExam system is used, end to end**. It follows the
examination lifecycle from an empty system to released results, role by role, naming the exact
screens, actions, and the rules the system enforces at each step. It is written for classroom and
hands-on training; a trainer can run a cohort straight down this document.

> Terminology: **Board** = the central examination authority (sees everything). **Institution** =
> an affiliated college/campus (sees only its own data). The system is **multi-tenant**: what a
> user can see is decided by their role *and* the scope of their account (Board-wide, or a specific
> institution). The same screen shows a Board user all institutions and an institution user only
> their own — enforced in the database, not just the UI.

---

## 0. The two applications

| App | Who | URL (production) | Sign-in |
|-----|-----|------------------|---------|
| **Candidate exam app** | Students sitting an exam | `https://iexam.osquare.solutions/` | 3-factor exam login (roll no + secret + session token) |
| **Board / Staff console** | All staff (Board + institution) | `https://iexam.osquare.solutions/console/` | Username + password (cookie session) |

Staff always work in the **console**. Candidates only ever touch the **exam app**, and only on exam
day. This guide is mostly about the console; the candidate flow is §9.

---

## 1. Roles at a glance

Roles are seeded on first run. The Board can re-point a role's permissions but cannot delete these
system roles. A user's **scope** (Board vs a named institution) is set when the role is *assigned*,
not baked into the role — so "Registrar for College A" and "Registrar for College B" are the same
role with different scope.

| Role | Level | What they do in training terms |
|------|-------|-------------------------------|
| **Board Administrator** | Board | Sets up the whole system: users, roles, institutions/campuses/venues, courses/semesters/subjects, settings. |
| **Exam Setter** | Board | Writes questions and authors papers; submits them for review. |
| **Exam Checker** | Board | Reviews/approves questions and papers (the second pair of eyes). |
| **Exam Registrar** | Board | Runs examinations day-to-day: scheduling, venues/sittings, candidate registration, credentials, admit cards, attendance. |
| **Exam Controller** | Board | Owns results and live-exam control: monitoring, incidents, time extensions, disqualifications, result release/withhold/override. |
| **Controller Assistant** | Board | Read-mostly helper for the Controller: monitoring, attendance scan, result view/export. |
| **Center Invigilator** | Board | On the floor at a center: scans attendance, watches the live monitor. |
| **Institution Administrator** | Institution | Manages their college's users, students, enrollments, documents; submits registrations. |
| **Factotum / Institution Rep** | Institution | Front-line institution data entry: students, enrollments, documents, registration submission. |

The **console navigation** a user sees is driven by their permissions — a user only sees the tabs
they can act in. The tabs are: Dashboard, Examinations, Question bank, Papers, Registrations,
Organization, Audit.

---

## 2. The lifecycle in one picture

```
   SET UP MASTER DATA            BUILD THE CONTENT           RUN THE EXAM                 CLOSE OUT
   (Board Administrator)         (Setter → Checker)          (Registrar → Controller)     (Controller)
 ┌───────────────────────┐    ┌──────────────────────┐    ┌─────────────────────────┐   ┌──────────────┐
 │ Institutions/campuses │    │ Question bank        │    │ Examination scheduling  │   │ Monitor live │
 │ /venues               │ →  │  Draft→Submit→Approve│ →  │  Draft→Schedule→Publish │ → │ Auto-score   │
 │ Courses/semesters     │    │ Paper authoring      │    │ Registration (eligible) │   │ Release/     │
 │ /subjects             │    │  Configure→Validate  │    │ Credentials + admit card│   │  withhold    │
 │ Users & roles         │    │  →Submit→Approve     │    │ Attendance → Exam → Submit│  │ Export       │
 └───────────────────────┘    │  (frozen snapshot)   │    └─────────────────────────┘   └──────────────┘
                              └──────────────────────┘
```

Each arrow is a **state transition** the system guards. You cannot skip a stage: e.g. an exam
cannot go live until its paper is Approved and frozen, and a candidate cannot be registered unless
the eligibility engine passes them.

---

## 3. Stage 1 — Master data setup (Board Administrator)

Goal: give the system the real-world structures everything else hangs off. Do this once per
Board, then maintain as things change.

### 3.1 Organization (console → **Organization** tab)
Three sub-tabs, done in order:
1. **Institutions** — *Add institution* (code, name, contact, address). These are the affiliated
   colleges. Status is Active/Suspended.
2. **Campuses** — *Add campus* under a chosen institution.
3. **Venues** — *Add venue* (exam halls / computer labs), optionally linked to a campus, with a
   seating **capacity**. Venues are where sittings happen.

> Permissions: listing needs `reports.view`; creating needs `institutions.manage`,
> `campuses.manage`, `venues.manage` respectively. A Board Administrator has all three.

### 3.2 Academic structure (Board Administrator; APIs today, console screens are a later slice)
The academic hierarchy the papers and eligibility rules depend on:
```
Course  →  CourseVersion (v1, v2…)  →  Semester (1..N)  →  Subject (mapped per semester, with weightage)
```
- **Course** (e.g. "Diploma in Nursing") with a qualification type.
- **Course version** — a syllabus revision; students belong to a version. Has a semester count.
- **Semesters** — each with its own passing %.
- **Subjects** — created once, then **mapped into a semester** with a weightage and an
  "exam-eligible" flag. Only exam-eligible subjects appear in paper authoring.

> This is the data the paper **Configure** form reads: course version → semesters → the semester's
> subjects.

### 3.3 Users & roles
Board Administrator creates staff accounts and assigns a role **with a scope**. For institution
staff, scope = that institution, which is what limits them to their own data everywhere.

**Training checkpoint:** create one institution, one campus, one venue, one course→version→
semester→4 subjects, and one user per role. The rest of the course uses these.

---

## 4. Stage 2a — Question bank (Exam Setter → Exam Checker)

Console → **Question bank** tab.

### 4.1 Author questions (Setter, `questions.create`)
- Pick a subject, *New question*: choose type (True/False, Single choice, Multiple choice),
  difficulty (Easy/Medium/Difficult/Expert), marks, negative marks, the stem, and the options with
  the correct one(s) marked.
- Save → the question is **Draft**.
- Bulk route: **Excel import** — download the template, fill many questions, upload for a
  validated preview, then commit. Errors are reported per-row before anything is saved.

### 4.2 Workflow to approved
```
Draft ──submit──► Submitted ──check──► Checked ──approve──► Approved
                     │                                 ▲
                     └──────────── reject ─────────────┘  (Rejected / back to Draft)
```
- Setter **submits**; Checker (`questions.check`, `questions.approve`) **reviews** and approves or
  rejects.
- **Only Approved questions can be drawn into a paper.** This is why paper validation checks the
  bank has enough approved questions per (subject, difficulty).

> Separation of duties: the Setter who writes a question cannot approve it. Different roles.

---

## 5. Stage 2b — Paper authoring (Exam Setter → Exam Checker)

Console → **Papers** tab. This is the heart of content build and the newest console screen.

### 5.1 Create the paper (Setter, `papers.create`)
*New paper* → code, title, **exam type**, **course version**.
- Exam types: **Modular**, **Semester-End**, **Comprehensive**.
- A **Draft version (v1)** is created automatically. You now configure that version.

### 5.2 Configure the structure (Setter, the **Configure** button on a Draft/Returned paper)
The configure form has four parts; the system validates all of them.

1. **Structure** — paper mode (Fixed = everyone gets the same paper; Pool = per-candidate draw),
   duration, total questions, total marks, passing %, (Comprehensive also: comprehensive pass %),
   multi-answer scoring policy, question ordering, and flags (negative marking, shuffle options,
   allow back navigation).
2. **Semesters** — choose **exactly one** for Modular/Semester-End, **one or more** for
   Comprehensive. Picking semesters loads their subjects.
3. **Subject distribution** — for each included subject set its **Question %** and **Marks %**.
   Live pills show the running totals; both must equal **100%**.
4. **Difficulty rules** — add rows of *(subject, difficulty, question count, marks per question,
   negative per question)*. Live pills show rule question/marks totals against the paper totals.

Press **Save & validate**. The validator enforces, and lists any failures:
- semester count matches the exam type,
- subject question-% and marks-% each total 100,
- rule question counts total the paper's total questions, and rule marks total the paper's marks,
- each subject's rule questions equal its **weightage allocation** (a fair Hamilton split of the
  total across subjects by their question %),
- the question bank actually has **enough Approved questions** for every (subject, difficulty)
  bucket a rule asks for.

Fix anything red, save again. A paper that validates clean is ready to submit.

### 5.3 Approval & freeze
```
Draft ─configure─► Draft ─submit─► Submitted ─review─► Approved  (snapshot frozen)
  ▲                                   │  │
  └────────── Returned ◄──── return ──┘  └── reject ──► Rejected
```
- Setter (`papers.submit`) **submits for review**.
- Checker (`papers.review`/`approve`/`reject`) **Approves**, **Returns** (sends back editable), or
  **Rejects**.
- **Approve freezes an immutable snapshot** of the paper — the exact questions/options that will be
  delivered. Everything downstream (exam delivery, scoring) reads the snapshot, never the live bank,
  so later edits to the bank cannot change a sealed paper.

---

## 6. Stage 3a — Examination scheduling (Exam Registrar)

Console → **Examinations** tab. An *examination* is a scheduled event that uses an approved paper.

### 6.1 Lifecycle
```
Draft ─schedule─► Scheduled ─publish─► Published ─close registration─► RegistrationClosed
      ─lock─► Locked (candidate papers generated) ─go-live─► Live ─(window ends)─► Closed
```
- **Schedule** sets the registration window and the exam window (open/close times).
- **Publish** makes it visible for registration.
- **Venues & sittings** — attach venues and create **sittings** (a venue + a start time + last
  start time + capacity). Candidates are seated into sittings.
- **Close registration** stops new registrations.
- **Lock** generates each candidate's paper from the frozen snapshot (for Pool mode, the per-
  candidate draw happens here). After lock, the roster is fixed.
- **Go-live** opens the exam for delivery during the window.

### 6.2 Candidate registration (console → **Registrations** tab)
1. **Institution** staff (`registrations.submit`) submit candidates for their college; or a Registrar
   registers directly.
2. On submit, the **eligibility engine** runs automatically and either accepts or rejects with a
   reason. Eligibility checks include the **35.7-month rule** and **prior-pass** logic from the
   course rules. Ineligible candidates are rejected with a readable reason — not silently dropped.
3. **Registrar** (`registrations.approve`/`reject`) approves or rejects submitted registrations.
   The screen filters by status (Submitted/Approved/Rejected/…).

### 6.3 Credentials & admit cards (Registrar)
- **Exam credentials** — generate each candidate's secret login factor (re-generatable, retrievable
  for reissue).
- **Admit cards** — generate the printable admit card carrying a **signed QR** used for attendance.

---

## 7. Stage 3b — Exam day

### 7.1 Attendance (Invigilator / Registrar, `attendance.scan`)
At the center, staff **scan the admit-card QR** to mark a candidate **PRESENT**. A manual override
exists (`attendance.manual-override`) for edge cases (damaged card, verified identity). Only present
candidates can start.

### 7.2 Candidate login & exam (candidate app, §9 for detail)
Candidates sign in with the **three factors** (roll number + the generated secret + a per-sitting
session token), read the rules, and take the exam.

### 7.3 Live control (Exam Controller)
From the **Dashboard**, the Controller watches each exam live (registered / not-started /
in-progress / submitted / auto-submitted / disqualified / scored). Controller powers:
- **Time extension** for a candidate/sitting (`time.extend`),
- **Reopen** an attempt (`attempts.reopen`) or **disqualify** (`attempts.disqualify`),
- **Incident** logging (`incidents.manage`).

---

## 8. Stage 4 — Results (Exam Controller)

### 8.1 Scoring
Scoring is **automatic on submit** (and re-runnable). The scoring engine marks against the frozen
snapshot's answer key using the paper's multi-answer policy and negative-marking settings, assigns an
outcome (Pass/Fail/Absent/Disqualified/Withheld) and a grade band.

### 8.2 Release & corrections (console → **Examinations** → results; Dashboard summary)
- **Results summary** per exam: totals, pass/fail/absent, averages, grade distribution.
- **Release** results for an exam (`results.release`) — makes them visible to institutions/
  candidates per the exam's release policy.
- **Withhold** an individual result (`results.withhold`) with a reason, or **release** it later.
- **Override** a result (`results.override`) — a controlled, **audited** correction.
- **Export** results (`results.export`) to a file for records.

> Every release/withhold/override is written to the **audit log** (hash-chained, tamper-evident).
> Overrides are open-and-audited: the change and its reason are visible, never hidden.

---

## 9. The candidate experience (exam app)

What a student actually does on exam day:
1. **Login** — enter roll number, the secret issued on the admit card, and the session token for
   their sitting. All three must match.
2. **Rules screen** — read instructions; the real server-authoritative **timer** is explained.
3. **Exam engine**:
   - Questions shown per the paper's ordering/shuffle settings.
   - Answers **auto-save** continuously (debounced, with server acknowledgement) — a dropped
     connection or closed laptop does not lose work.
   - The **timer is server-authoritative** via heartbeat; the client clock cannot be gamed.
   - Back navigation only if the paper allows it.
4. **Submit** — on submit (or auto-submit when time expires) the attempt is scored immediately.
5. **Result screen** — shows the outcome **only if** the exam's release policy allows candidates to
   see it; otherwise a "submitted, results pending" message.

---

## 10. Monitoring & audit (ops roles)

- **Dashboard** (`monitoring.view`) — live exam counts, plus **system health**: outbox backlog,
  notification queue, scoring backlog, unswept expired attempts. This is the daily operations view.
- **Audit** (`audit.view`) — every sensitive action (who/what/when/before/after), filterable by
  entity, action, institution, and date. Entries are **hash-chained** so tampering is detectable.
  `audit.view-override-detail` reveals full before/after payloads for overrides.

---

## 11. Multi-tenancy in practice (what each user sees)

The same screens behave differently by scope — important to teach so institution users aren't
confused:

| Screen | Board user sees | Institution user sees |
|--------|-----------------|------------------------|
| Organization | all institutions/campuses/venues | (institution staff generally don't have this tab) |
| Registrations | all candidates across institutions | only their own institution's candidates |
| Students | everyone | only their institution's students |
| Results | all | only their institution's results |

This isolation is enforced by **database row-level security**, not just hidden in the UI — an
institution account cannot reach another institution's rows even via the API.

---

## 12. Training checkpoints (suggested hands-on labs)

1. **Setup lab** (Board Admin): create 1 institution + campus + venue; 1 course→version→semester→4
   subjects; 1 user per role.
2. **Question lab** (Setter+Checker): author 20 questions across 4 subjects/2 difficulties; submit;
   Checker approves. Try the Excel import.
3. **Paper lab** (Setter+Checker): create a Semester-End paper; configure 40 questions / 40 marks /
   4 subjects at 25% each; add difficulty rules that total correctly; Save & validate until green;
   submit; Checker approves (watch it freeze).
4. **Exam lab** (Registrar): create an examination on that paper; add a venue + sitting; publish;
   register 5 candidates (watch eligibility accept/reject); approve; generate credentials + admit
   cards; lock; go-live.
5. **Delivery lab**: scan attendance; take the exam as a candidate (auto-save, timer, submit).
6. **Results lab** (Controller): view the summary; release results; withhold one with a reason;
   export. Then open **Audit** and find every action you just took.

---

## 13. Quick reference — permission → where it's used

| Permission | Screen / action |
|------------|-----------------|
| `institutions.manage` / `campuses.manage` / `venues.manage` | Organization → create |
| `questions.create` / `questions.check` / `questions.approve` | Question bank author/review |
| `papers.create` | Papers → New paper, Configure |
| `papers.submit` | Papers → Submit for review |
| `papers.review` / `papers.approve` / `papers.reject` | Papers → Approve/Return/Reject |
| `examinations.schedule` / `publish` / `cancel` | Examinations lifecycle |
| `sittings.set-time` | Examinations → sittings |
| `registrations.submit` | Registrations → register candidate (institution) |
| `registrations.approve` / `reject` | Registrations → approve/reject |
| `credentials.generate` / `admitcards.generate` | Registrar credential/admit-card actions |
| `attendance.scan` / `attendance.manual-override` | Exam-day attendance |
| `monitoring.view` | Dashboard |
| `results.release` / `withhold` / `override` / `export` | Results management |
| `audit.view` / `audit.view-override-detail` | Audit |

---

*This document describes the system as built. Screens noted as "a later slice" (academic master-data
management, credentials/admit-card UI) are exposed via API today and are being added to the console
incrementally; the flow and permissions above are the trainable target and do not change.*
