# 06 — Examination Engine: Randomization, Autosave, Timer

## 1. Randomization methodology

### 1.1 Principles
- Source of randomness: `System.Security.Cryptography.RandomNumberGenerator.GetInt32` (CSPRNG). No `System.Random`.
- Selection draws only from the **approved snapshot** of the paper version.
- The result of randomization is **persisted** (`CandidatePaper` + `CandidatePaperItem`), never recomputed.
  Reconnects reload the persisted paper → identical order and options.
- Options are identified internally by `CanonicalIndex`; the stored `OptionOrder` (e.g. `"3,1,4,2"`) maps
  display position → canonical option. Scoring uses canonical indices only, so shuffling can never corrupt
  the answer mapping.

### 1.2 Paper modes (chosen per paper version)

| Mode | Question set | Order | Options |
|------|--------------|-------|---------|
| **Fixed** | Same approved list for every candidate | Shuffled per candidate (or fixed, if configured) | Shuffled per candidate unless `LockOptionOrder` |
| **Pool** | Per-candidate draw from buckets (subject × difficulty [× topic]) | Shuffled per candidate | Shuffled per candidate unless locked |

### 1.3 Pool-mode algorithm

```
input: snapshot S, rules R = {(subject, difficulty, topic?, count k, marks m, negative n)}
for each rule r in R:
    pool P_r = snapshot questions matching r (approved, not excluded)
    assert |P_r| ≥ k_r                           -- guaranteed by approval validation
    pick k_r distinct questions from P_r by partial Fisher–Yates with CSPRNG
    (optional) exposure balancing: weight by 1/(1+timesAssignedInThisExam)  -- off by default
items = union of picks, each carrying rule marks m_r, n_r
order:
    OrderingMode = FullShuffle      → Fisher–Yates over all items
    OrderingMode = SectionedShuffle → subjects in configured order, shuffle inside each section
    OrderingMode = Fixed            → rule order, then question code
for each item with ≥ 3 options and !LockOptionOrder: Fisher–Yates over canonical option indices
True/False: never shuffled (True, False)
persist CandidatePaper(OrderHash = SHA-256(item ids ‖ option orders))
```

Invariants (asserted by unit/property tests on 100k generated papers):
total questions, total marks, per-subject counts & marks, per-difficulty counts are identical for every
candidate; no question appears twice; every option order is a permutation.

**Uniqueness**: for papers ≥ 10 questions, the generator rejects and re-draws when `OrderHash` collides with
another candidate in the same sitting (probability is negligible but checked). Randomization reduces, but does
not eliminate, collusion — it is one layer alongside supervision, attendance, single session, server timer
and audit (brief §40).

**Fairness note**: difficulty labels are a Setter judgment. Pool mode guarantees identical *labelled* structure,
not identical empirical difficulty. Phase 9 adds item analysis (facility/discrimination indices) to flag
mis-labelled questions.

### 1.4 When papers are generated
At `RegistrationClosed → Locked`, a Hangfire job generates papers for all approved registrations in batches
of 1,000 using `SqlBulkCopy` (10k candidates × 100 items ≈ 1M rows, ~1–2 min). Late approvals (exceptions)
get their paper generated on approval. If a paper is somehow missing at start, it is generated inline
(idempotent: unique index on `RegistrationId`).

## 2. Paper delivery

On start the client makes **one** request: `GET /exam-api/v1/attempt/paper` →
`{ attempt, deadlineUtc, serverNowUtc, items[ {slot, type, text, images[], options[ {pos, text, image} ]} ], answers[] }`.

- Snapshot content is cached in Redis (and in-process `HybridCache`) **per snapshot**, so 10k candidates
  sharing a snapshot hit the DB once. The per-candidate part is only the slot → (question, option order) list.
- Payload target ≤ 150 KB gzip/brotli for 100 questions without images; images via CDN + SAS.
- No correctness data in the payload (doc 04 §7).

## 3. Autosave methodology

### 3.1 Client
- Every answer change produces a journal entry `{slot, selectedPositions[], markedForReview, seq}` where
  `seq` is a per-attempt monotonically increasing integer, persisted to **IndexedDB first**.
- Changes are **debounced 800 ms** and sent as a batch: `PUT /exam-api/v1/attempt/answers`
  `{ entries: [...] }` with `Idempotency-Key`.
- Save status indicator per question and globally: *Saving… / Saved ✓ (server time) / Offline — will retry*.
- Retries: exponential backoff 1 s → 2 → 4 → 8 → max 15 s, with jitter; unlimited until deadline.
- A periodic flush every 30 s sends any unacknowledged entries (covers missed events).
- Navigation is never blocked by saving.

### 3.2 Server
```sql
-- per entry, inside one transaction for the batch (stored procedure dlv.usp_SaveAnswers, TVP input)
MERGE dlv.CandidateAnswer WITH (HOLDLOCK) AS t
USING @Entries AS s ON t.AttemptId = @AttemptId AND t.SlotNo = s.SlotNo
WHEN MATCHED AND s.ClientSeq > t.ClientSeq THEN
  UPDATE SET SelectedMask = s.Mask, MarkedForReview = s.Review, ClientSeq = s.ClientSeq, SavedAtUtc = SYSUTCDATETIME()
WHEN NOT MATCHED THEN
  INSERT (AttemptId, SlotNo, SelectedMask, MarkedForReview, ClientSeq, SavedAtUtc) VALUES (...);
```
Preconditions checked in the same procedure: attempt `InProgress`, session active, `SYSUTCDATETIME() ≤ DeadlineUtc + Grace`.
- Display positions are translated to the canonical bitmask on the server, using the stored option order.
- Validation: single-answer types must have ≤ 1 selection; positions within range.
- **ACK = HTTP 200 after COMMIT**, returning `{ ackedSeq, serverNowUtc }`. The client deletes journal entries ≤ `ackedSeq`.
- Out-of-order/duplicate deliveries are harmless (`ClientSeq` guard → idempotent).
- `AnswerEvent` history is written asynchronously (Redis Stream → batched bulk insert by Worker every 2 s).
  It is forensic, not authoritative; the authoritative state is `CandidateAnswer`.

### 3.3 Guarantees
| Event | Outcome |
|-------|---------|
| Browser refresh / tab close | Reload → paper + server answers; IndexedDB journal replays un-ACKed entries |
| Network drop | Journal retains entries; retried on reconnect; status shows "Offline" |
| App server restart | Stateless; in-flight request fails → client retries (idempotent) |
| DB zonal failover | Committed = replicated synchronously within region → ACKed answers survive |
| Redis loss | No answer data in Redis; sessions re-validated from SQL |

## 4. Server-authoritative timer

### 4.1 Definitions
| Term | Definition |
|------|-----------|
| Scheduled time | `Sitting.StartsUtc` (or `WindowOpensUtc`) |
| Start eligibility time | `max(WindowOpensUtc, Sitting.StartsUtc)` |
| Last permitted start | `min(LastStartUtc, Sitting.LastStartUtc)` |
| Candidate start | `Attempt.StartedAtUtc = SYSUTCDATETIME()` at successful start |
| Candidate deadline | `DeadlineUtc = min(StartedAtUtc + Duration + Σ approved extensions, WindowClosesUtc [+ Board override])` |
| Global closing time | `WindowClosesUtc` — no attempt may run beyond it unless Board explicitly overrides for an incident |

Accessibility extensions (Q-06) and incident extensions update `DeadlineUtc` via an audited command.

### 4.2 Client clock synchronization
- Every response carries `serverNowUtc`. The client computes `offset = serverNow − (clientSendTime + rtt/2)`,
  keeps the median of the last 5 samples, and renders `remaining = deadlineUtc − (Date.now() + offset)`.
  Changing the device clock therefore has no effect.
- A **heartbeat every 60 s** (`POST /exam-api/v1/attempt/heartbeat`) refreshes offset/deadline (picks up
  extensions) and updates presence. It touches **Redis only** (no SQL): 10k / 60 s ≈ 170 req/s.
- No per-second server calls; no WebSocket for candidates.

### 4.3 Enforcement
- Saves after `DeadlineUtc + Grace` are rejected with `ATTEMPT_DEADLINE_PASSED`. `Grace` (default **5 s**,
  Board-configurable 0–15 s) absorbs network transit of saves sent before the deadline; it is documented
  as part of the exam policy.
- At `remaining = 0` the client freezes the UI (read-only), flushes the journal once, then calls submit.
- The **server finalizes regardless of the client**:
  - *Sweeper* (Hangfire, every 15 s): `UPDATE TOP (500) dlv.Attempt SET Status = AutoSubmitted … OUTPUT …
    WHERE Status = InProgress AND DeadlineUtc + @Grace < SYSUTCDATETIME()` (filtered index), then enqueues scoring.
  - *Lazy check*: any candidate request for an expired attempt finalizes it first.

## 5. Expiry & edge-case policies

| Situation | Policy |
|-----------|--------|
| Disconnected at expiry | Sweeper auto-submits with last ACKed answers. Un-ACKed local answers are not counted; the UI warned continuously ("Offline – N answers not yet saved"). Invigilator may log an incident; Controller can reopen with a time extension (audited) if the outage is verified. |
| Browser closed | Same as above. Reopening before deadline resumes with the remaining *server* time (time keeps running). |
| Unanswered questions | Scored 0 (no negative marks). Review screen lists them before submission. |
| Autosave pending at expiry | Accepted only if received by `DeadlineUtc + Grace`. |
| Logged in on two devices | One active session. New login → previous session `Superseded` (its saves get 409 `SESSION_SUPERSEDED`, UI shows a lock screen); incident logged. Board option: require invigilator unlock instead. |
| Candidate submits early | Confirmation dialog listing unanswered/marked questions (configurable on/off); submit is idempotent. |
| Double submit / retries | `UPDATE … SET Status = Submitted WHERE Id = @id AND Status = InProgress` — exactly one winner; others return the existing outcome. |
| Platform incident | Controller `Suspend` examination: deadlines frozen (remaining time stored), resumed with recomputed deadlines. |
| Late start (after `LastStart`) | Refused unless Registrar grants an individual exception (audited). |
| Start close to window close | Deadline capped at `WindowClosesUtc` (shorter attempt) — UI warns before starting; Board may disallow (then `LastStart = WindowCloses − Duration`). |

## 6. Submission flow (idempotent)

```mermaid
sequenceDiagram
  participant C as Candidate SPA
  participant X as ExamApi
  participant DB as SQL
  participant W as Worker
  C->>X: POST /attempt/submit (Idempotency-Key)
  X->>DB: BEGIN, flush pending entries, UPDATE Attempt SET Status=Submitted WHERE Status=InProgress
  alt row updated (winner)
    X->>DB: score in-process, INSERT Result (IsCurrent=1) + SubjectResults + Outbox(ResultCalculated), COMMIT
  else already final
    X->>DB: SELECT existing Result
  end
  X-->>C: 200 {outcome (if release=Immediate) | "awaiting release"}
  W->>DB: Outbox → generate result card PDF → Blob → ntf messages (Email, WhatsApp)
```
Scoring is CPU-only over ≤ a few hundred items (~sub-millisecond), so it runs inline; PDF and messaging are
asynchronous so their failures never affect completion (brief §28).

## 7a. Sign-in and pre-start rules screen

**Three-factor sign-in** (confirmed): enrollment number (Board Student ID) + **CNIC/B-Form** + exam
password/OTP. All three must match the approved registration; the candidate is also already marked `Present`
(QR attendance) at a supervised center. Failures are rate-limited and locked per doc 04.

After sign-in and before Start, a **full-screen instructions / rules screen** is shown (content configurable
per examination by the Board/Registrar), covering at least:

- the exam rules and code of conduct, and consequences of violations;
- how the system works — question navigation, Mark for review, Clear answer, save indicator, that answers save
  automatically;
- how the timer works — **the duration begins only when you click _Start Exam_**, and the countdown then
  follows server time;
- how to finish — click **_End Exam_** when done; what auto-submit on timeout means;
- warnings — do **not** power off the computer, close the browser, or open another session; a dropped
  connection is recoverable but the clock keeps running; raise your hand for the invigilator on any problem.

The candidate must tick an acknowledgement checkbox to enable the **Start Exam** button. Clicking **Start
Exam** is the single action that creates the attempt and fixes `StartedAtUtc`/`DeadlineUtc` server-side
(doc 06 §4.1). The rules screen can be reopened read-only during the exam via a Help/Instructions link.

## 7b. Exam UI (candidate)

Header: candidate name/ID/photo, exam title, subject/section, countdown (server-synced), save indicator.
Body: question N of M, text (RTL-aware), options (radio for TF/Single, checkbox for Multi), Previous / Next,
Mark for review, Clear answer. Side panel: navigation grid with five states — Unanswered, Answered, Marked,
Answered+Marked, Current (colour **and** icon/shape for accessibility). Review screen before ending, reached
from the **End Exam** button (the candidate's submit action; §6), which lists unanswered/marked questions and
asks for confirmation. Keyboard: ←/→ navigation, 1–5 select, M mark. No external fonts/scripts; works at 1 Mbps.
