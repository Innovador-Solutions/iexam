# 00 — Decisions, Assumptions & Open Questions

Nothing here is silently assumed: every item is either **Confirmed** (by you), **Recommended** (my proposal —
treated as accepted unless you object), or **Open** (I need an answer before the phase noted).

## A. Confirmed decisions

See the table in [README](README.md#confirmed-stakeholder-decisions-2026-12-01).

## B. Recommended decisions (accepted unless you object)

| ID | Decision | Rationale |
|----|----------|-----------|
| R-01 | **.NET 10 (LTS)**, ASP.NET Core, EF Core 10, C# 14 | Current LTS (support to Nov 2028). |
| R-02 | **SQL Server 2022 / Azure SQL Database (Business Critical, zone-redundant)** | Local SSD + synchronous zone replicas: low-latency durable autosave writes. |
| R-03 | **Modular monolith**, three deployable hosts from one codebase: `Api` (staff portals), `ExamApi` (candidate delivery), `Worker` (jobs) | Lets the exam engine scale independently without microservice overhead. |
| R-04 | Cookie-based auth (HttpOnly, Secure, SameSite=Strict) + antiforgery for SPAs; **no JWT in browser storage** | Eliminates token theft via XSS from storage. |
| R-05 | Super Admins live in a **separate identity store** (`sec.PlatformAdmins`), separate auth scheme, separate SPA & host name | Super Admin is not a tenant role; cannot leak into tenant user directories. |
| R-06 | Tenant isolation = authorization scopes + EF Core global query filters + **SQL Server Row-Level Security** (defense in depth) | Prompt §4: isolation at API, service and DB level. |
| R-07 | Internal `BIGINT` clustered keys; APIs expose only random `UNIQUEIDENTIFIER` *PublicId* | Index performance + IDOR resistance. |
| R-08 | **Immutable paper snapshot** at approval; candidate papers generated in background before the exam, not at start | Removes the "10k start" generation spike; stable on reconnect. |
| R-09 | Autosave writes **directly and synchronously to SQL**; ACK only after commit; client-side IndexedDB journal | "No acknowledged answer lost" is provable. |
| R-10 | Candidates do **not** hold WebSockets; plain HTTPS + 60 s heartbeat. SignalR only for staff monitoring | 10k sockets avoided; monitoring fed by aggregated counters. |
| R-11 | Exam passwords: 10 chars, CSPRNG, unambiguous alphabet (~50 bits); verified via **HMAC-SHA256 with Key-Vault pepper** | High-entropy random secrets do not need slow hashing; avoids 10k × PBKDF2 CPU burst at login. |
| R-12 | Exam password also kept **envelope-encrypted** (Key Vault) *only until the exam window closes*, then destroyed | Enables printed slips & re-send without regenerating (all access audited). **See Q-05.** |
| R-13 | Background jobs: **Hangfire** (SQL storage, separate `iexam_jobs` DB) + transactional **outbox** table | Free, mature, retries & dashboard; no paid bus library. |
| R-14 | PDF: **QuestPDF**; Excel: **ClosedXML**; QR: **QRCoder**; validation: **FluentValidation**; OpenAPI: built-in + Scalar UI | All OSS. QuestPDF Community licence is free only below USD 1M annual revenue — **see Q-16**. |
| R-15 | Frontend: Vite + React 19 + TypeScript, **MUI + MUI X DataGrid (MIT)**, TanStack Query, React Hook Form + Zod; API client generated from OpenAPI | Mature enterprise component set. |
| R-16 | Results show **ABSENT / DISQUALIFIED / WITHHELD** in addition to PASS/FAIL | An absent candidate is not a FAIL. |
| R-17 | Store UTC (`datetime2`/`datetimeoffset`), display Asia/Karachi | Correct window math. |
| R-18 | Load tests: **k6** scripts, executed from distributed generators (ACI/AKS) | Azure Load Testing does not run k6 natively; JMeter alternative documented. |
| R-19 | Build an **exam-engine walking skeleton + 10k load spike early** (end of Phase 2) | De-risks the hardest NFR before building 40 admin screens. |
| R-20 | "System Admin" in the brief = **Board Administrator** role (tenant-level-Board), distinct from Super Admin | Resolves naming ambiguity. |
| R-21 | Exam Setter *proposes* dates; **Exam Registrar owns the schedule** | Brief lists date in both §11 and §7C. |
| R-22 | Marks in pool mode are defined **per rule bucket** (subject × difficulty), not taken from individual bank questions | Otherwise candidates get different total marks. Bank marks remain the default for fixed papers. |
| R-23 | Default single-session policy: new login **supersedes** old session; Board may switch to *invigilator unlock required* | Machine crashes at centers are common. |
| R-24 | Candidates never see the answer key after the exam (configurable later) | Protects bank reuse. |

## C. Questions resolved with stakeholder (2026-12-02)

| ID | Resolution |
|----|------------|
| Q-01 | **Resolved.** Venues are a reusable catalogue (`ExamVenue`) independent of campus — a venue may be a campus or a separately hired hall. Added to the DB and chosen per examination. Within the ≤24 h exam lifetime, the **Exam Controller/Assistant sets each venue's exam time**; capacity optional. |
| Q-02 | **Resolved.** Student portal = Student ID + OTP (email/WhatsApp). |
| Q-03 | **Resolved.** Timing clarified: students start individually across the venue's window; the **duration clock starts only when the student clicks Start** (after the rules screen). Still load-tested for the worst case (10k start within 5 min). |
| Q-04 | **Resolved (as recommended).** v1 online-only with client journal + Controller incident extension; offline center server out of scope. |
| Q-05 | **Resolved.** Retrievable password (R-12): encrypted copy kept until exam close, every access audited. |
| Q-06 | **Resolved (as recommended).** `TimeExtension` with approval & audit. |
| Q-07 | **Resolved.** Per-subject question % and marks % may differ (doc 07). |
| Q-08 | **Resolved (as recommended).** Subject-level difficulty wins; overall applied per subject when only overall given. |
| Q-09 | **Resolved.** CNIC/B-Form **required**, unique Board-wide. Entered by the student at **exam sign-in** (see D-GOV below / three-factor login). |
| Q-10 | **Resolved (as recommended).** Board-generates the Student/enrollment ID, immutable. |
| Q-12 | **Resolved (as recommended).** Allowed via separate scoped assignment with SoD. |
| Q-13 | **Resolved (as recommended).** Fees/payments out of scope v1. |
| Q-14 | **Resolved (as recommended).** Appeals out of scope v1 except audited reopen/re-score. |
| Q-15 | **Resolved (as recommended).** Mobile exam-taking disabled by default. |
| Q-16 | **Resolved.** QuestPDF **Community (free)** licence only — the Board is a non-commercial examination authority; no paid libraries. |

### Still open

| ID | Question | My recommendation | Needed by |
|----|----------|-------------------|-----------|
| Q-11 | **Data retention** periods for attempts/answers, photos, audit logs | Results & cards permanent; answers 7 y; photos active + 7 y; audit 10 y | Phase 10 |
| Q-17 | **WhatsApp**: does the Board already have a verified Meta Business account & number? Templates need Meta approval (~1–2 weeks) | Start Meta verification now, in parallel | Phase 6 |

## D. Three-factor exam sign-in (confirmed)

Candidate exam login requires **all three**: enrollment number (Board Student ID) + **CNIC/B-Form** + exam
password/OTP. All three must match the approved registration. This replaces the earlier two-factor exam login
in doc 04/05/06. CNIC is verified (not merely captured) and is an additional identity binding at the center.

## D-GOV. Evaluation-parameter authority (confirmed — open & audited)

The Board sets each examination's subject weightage, marks and pass criteria. An authorized **override**
(e.g. correcting a Board error, or central control before publish) may change these parameters, under these
rules, which are **the only** way parameters change:

- Every override is **recorded and attributed** (actor, timestamp, before/after values, reason) in the
  immutable hash-chained audit log.
- The Board is **always shown that an authorized override occurred** on an examination (a visible flag/notice).
  **Visibility of the override *detail*** (who/what/why) is governed by normal permissions — the Board can
  restrict which Board users see the specifics.
- A reason is **mandatory** for every override.
- Overrides before results are published follow the paper re-approval/snapshot rules (doc 05); overrides after
  publication trigger a re-score and a new result revision with re-notification (doc 07 §6).

> Explicitly **not** built: any capability to hide the *existence* of a change from the Board, or to display
> fabricated "unchanged" parameters while different ones are used. The system never shows the Board values
> that contradict what was actually used to evaluate candidates. (See §47 First-Task note.)

## F. Finalized client business rules (2026-12-02) — see doc 11

These are **mandatory** and supersede any conflicting option above or in the brief. Full spec in
[doc 11](11-enrollment-eligibility-and-comprehensive.md).

- **Two registrations:** Course Enrollment (new, institution-created, reflected in Board DB + dashboards) and
  Exam Registration (existing). Exam registration is made against an active, approved enrollment.
- **Matric prerequisite:** enrollment requires uploaded Matric marksheet **and** pass certificate; the system
  OCR-extracts their printed details, the **Factotum manually verifies and approves** (OCR is never approval),
  then originals are archived. Enrollment cannot be approved until verification is complete. Corrections are
  audited; Factotum id + timestamp recorded. OCR engine is pluggable (trial on the client's samples — Q-OCR).
- **35.7-month rule:** a student cannot be **registered** for the 6th-semester (Final Year) exam unless
  ≥ 35.7 months elapsed from **Matriculation Examination Date** to the **exam registration date**. Configurable
  (Board Academic Settings, default 35.7). Evaluated on the registration date; the registration date and matric
  date used are **pinned in an immutable eligibility snapshot** so later exam-date changes can't alter the
  decision. Decimal-month convention documented (doc 11 §5) and **requires Board approval before production**.
- **Eligibility list:** generated when an exam is created/opened by Registrar/Controller (per Board-assigned
  right); checks matric verified + duration rule + prior semester-end passes.
- **Comprehensive exam:** Registrar may create a Semester-End or a Comprehensive exam spanning multiple
  semesters; the Setter includes/excludes subjects (4–7 per semester). Comprehensive passing is **overall
  aggregate only** — no per-subject or per-semester minimum; subject-wise marks kept for history. (Overrides
  doc 07's subject minimums for Comprehensive exams only.)

## E. Explicitly out of scope for v1 (per brief §40 or not requested)

Webcam/AI proctoring, face verification, browser lockdown, screen monitoring, fees/payments, appeals workflow,
subjective/descriptive questions, SMS gateway, multiple Boards (SaaS), Urdu UI (content is supported).
