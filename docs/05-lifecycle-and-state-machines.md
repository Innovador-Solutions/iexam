# 05 — Examination Lifecycle & State Machines

## 1. End-to-end lifecycle

```mermaid
flowchart TD
  subgraph Setup[Board setup]
    A1[Super Admin creates Board users] --> A2[Board registers institutions & campuses]
    A2 --> A3[Courses → versions → semesters → subjects]
    A3 --> A4[Exam centers]
  end
  subgraph Bank[Question bank]
    B1[Setter imports/creates questions] --> B2[Checker approves questions]
  end
  subgraph Paper[Paper workflow]
    C1[Setter creates paper version<br/>type, mode, weightage, rules, marking] --> C2{Availability validation}
    C2 -- insufficient questions --> C1
    C2 -- ok --> C3[Submit for checking]
    C3 --> C4{Checker}
    C4 -- return --> C1
    C4 -- reject --> C9[Rejected]
    C4 -- approve --> C5[Snapshot frozen + hash]
  end
  subgraph Sched[Scheduling & registration]
    D1[Registrar creates Examination<br/>windows, eligibility, sittings, release policy] --> D2[Publish → Registration open]
    D2 --> D3[Factotum registers & submits students]
    D3 --> D4{Registrar}
    D4 -- reject --> D3
    D4 -- approve --> D5[Credentials generated<br/>admit card + QR generated<br/>notifications queued]
    D5 --> D6[Registration closes → papers locked<br/>candidate papers pre-generated]
  end
  subgraph Day[Exam day]
    E1[QR scan → PRESENT] --> E2[Login: enrollment no. + CNIC + password/OTP]
    E2 --> E2b[Rules screen + acknowledge]
    E2b --> E3[Click Start Exam: duration & deadline fixed server-side]
    E3 --> E4[Answer · autosave · navigate · review]
    E4 --> E5{Submit or deadline}
    E5 --> E6[Attempt locked]
  end
  subgraph Res[Results]
    F1[Score immediately] --> F2{Release policy}
    F2 -- immediate --> F3[Shown on screen<br/>result card PDF<br/>email + WhatsApp to student & Factotum]
    F2 -- held --> F4[Controller releases] --> F3
    F3 --> F5[Controller reports & Excel exports]
  end
  Setup --> Bank --> Paper --> Sched --> Day --> Res
```

## 2. Exam paper version state machine (Setter/Checker)

```mermaid
stateDiagram-v2
  [*] --> Draft
  Draft --> Submitted: Setter submits (validation passes)
  Submitted --> Draft: Setter withdraws
  Submitted --> InReview: Checker opens
  InReview --> Returned: Checker returns w/ comments
  Returned --> Draft: Setter edits
  InReview --> Rejected: Checker rejects
  InReview --> Approved: Checker approves → snapshot frozen
  Approved --> Superseded: New version approved
  Approved --> Revoked: Modification requested (clone → new Draft)
  Rejected --> [*]
```

Rules
- `Draft → Submitted` requires: weightages sum to 100 %, difficulty mixes sum to 100 %, rule counts sum to
  `TotalQuestions`, marks sum to `TotalMarks`, and **question availability** (each bucket has ≥ required
  approved questions; Pool mode requires pool ≥ required × configurable factor, default 1.5×, warning below 2×).
- Any change after `Approved` = clone to new version (`Draft`), old version `Revoked`, notify Checker &
  Registrar, linked examinations flagged *needs re-approval* — allowed only while those examinations are not
  yet `Locked`; afterwards only with Board override (audited), which regenerates candidate papers.

## 3. Examination (scheduled offering) state machine (Registrar)

```mermaid
stateDiagram-v2
  [*] --> Draft
  Draft --> Scheduled: paper version Approved + windows valid
  Scheduled --> RegistrationOpen: at RegistrationOpensUtc (or manual publish)
  RegistrationOpen --> RegistrationClosed: at RegistrationClosesUtc
  RegistrationClosed --> Locked: candidate papers generated & verified
  Locked --> Live: at WindowOpensUtc
  Live --> Closed: at WindowClosesUtc and all attempts final
  Closed --> ResultsPublished: all results released
  Draft --> Cancelled
  Scheduled --> Cancelled
  RegistrationOpen --> Cancelled
  RegistrationClosed --> Cancelled
  Locked --> Cancelled: Board override
  Live --> Suspended: Controller (incident)
  Suspended --> Live: resume (+ time extension)
  ResultsPublished --> Archived
```

Time invariants (validated on save, all UTC):
`RegistrationOpens < RegistrationCloses ≤ WindowOpens ≤ LastStart < WindowCloses`,
`WindowCloses − WindowOpens ≤ 24 h`, `LastStart ≤ WindowCloses − Duration` (unless Board allows truncated
attempts — then deadline is capped, see doc 06).

## 4. Candidate state machines

A candidate's journey is three cooperating state machines; the UI shows a single derived status
(Registered / Approved / Present / Absent / In progress / Submitted / Disqualified / Cancelled).

### 4.1 Registration

```mermaid
stateDiagram-v2
  [*] --> Draft: Factotum selects student
  Draft --> Submitted: Factotum submits batch
  Submitted --> Approved: Registrar approves → credential + admit card
  Submitted --> Rejected: Registrar rejects (reason)
  Rejected --> Draft: Factotum corrects (before deadline)
  Approved --> Cancelled: Registrar cancels (reason) → credential & QR revoked
  Draft --> Withdrawn
  Submitted --> Withdrawn
```

### 4.2 Attendance

```mermaid
stateDiagram-v2
  [*] --> NotMarked
  NotMarked --> Present: QR scan valid / manual (reason)
  NotMarked --> Absent: window closes, never present (system)
  Present --> Disqualified: Controller (incident)
  Absent --> Present: manual correction (reason, audit) while window open
```

### 4.3 Attempt

```mermaid
stateDiagram-v2
  [*] --> NotStarted
  NotStarted --> InProgress: Start (checks pass) — DeadlineUtc fixed
  InProgress --> Submitted: Candidate submits
  InProgress --> AutoSubmitted: Deadline reached (sweeper or next request)
  InProgress --> Terminated: Disqualified by Controller
  Submitted --> Scored
  AutoSubmitted --> Scored
  Terminated --> Scored: scored as DISQUALIFIED
  Scored --> Reopened: Controller reopen (authorized, reason, policy)
  Reopened --> InProgress: new DeadlineUtc = now + granted minutes
```

### 4.4 Start validations (in order; first failure returns a specific error code)

1. Three-factor match: enrollment number + CNIC/B-Form + exam password (HMAC match), not expired/revoked, not locked by failures.
2. Registration `Approved`; student & institution active.
3. Examination `Live`; `now ∈ [WindowOpens, LastStart]` (and sitting's start window if sittings used).
4. Attendance `Present` if `RequireAttendance` (default ON — supervised centers).
5. No other attempt final for this registration (`MaxAttempts` applies to registrations, not restarts).
6. Attempt not `Terminated`; candidate not locked.
7. Device policy (mobile allowed? — Q-15).
8. Session policy: existing active session → supersede (default) or require invigilator unlock.

## 5. Results release

```mermaid
stateDiagram-v2
  [*] --> Calculated
  Calculated --> Released: policy Immediate (auto) or Controller releases
  Calculated --> Withheld: Controller withholds (reason)
  Withheld --> Released
  Released --> Superseded: re-score/reopen creates Revision n+1
```

Release triggers: on-screen display, result-card PDF generation (always generated, visibility gated),
notifications to student and Factotum.
