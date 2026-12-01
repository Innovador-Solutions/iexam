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

## C. Open questions (need your answer)

| ID | Question | My recommendation | Needed by |
|----|----------|-------------------|-----------|
| Q-01 | **Exam centers**: Are centers always a campus, or separate venues (hired halls)? Do you need seat/sitting capacity planning and center allocation? | `ExamCenter` entity (optionally linked to a campus) + **Sittings** with capacity; Registrar assigns center & sitting at approval | Phase 2 schema |
| Q-02 | **Student portal login** (view admit card/results): how do students sign in? | Student ID + one-time code sent to registered email/WhatsApp (no permanent password). Exam login stays Student ID + exam password | Phase 3 |
| Q-03 | **Peak pattern**: will ~10k candidates start at the *same* minute, or spread over sittings/the 24 h window? | Design & load-test for worst case: all 10k start within 5 min | Phase 2 spike |
| Q-04 | **Center connectivity**: if a center loses internet, is a local exam server (offline mode) required? | v1: client journal + time extension by Controller for incidents; offline center server is out of scope | Phase 1 approval |
| Q-05 | Accept **R-12** (encrypted password copy until exam close) or strict **hash-only** (every re-send/slip = regeneration)? | R-12 | Phase 6 |
| Q-06 | **Accessibility accommodations**: per-candidate extra time (e.g. +25%) approved by Registrar? | Yes — `TimeExtension` with approval & audit; still capped by global close time unless Board overrides | Phase 5 |
| Q-07 | **Semester-End weightage**: brief asks for both % of *questions* and % of *marks* per subject. Allow them to differ (fractional per-question marks), or one weight drives both? | Allow both; per-question marks derived with 2-dp precision and a documented residual rule (doc 07) | Phase 5 |
| Q-08 | **Overall vs subject difficulty**: when both given, which wins? | Subject-level wins; overall is then only validated/derived. If only overall given, apply it inside every subject | Phase 5 |
| Q-09 | **Student identity**: CNIC/B-Form mandatory? Unique across the Board (same person at two institutions)? | Optional by policy; when present, unique Board-wide (duplicate detection via keyed hash) | Phase 3 |
| Q-10 | **Student ID format**: Board-wide generated (e.g. `BOE-26-000123`) or institution-supplied? | Board-generated, immutable; institution roll no. kept separately | Phase 3 |
| Q-11 | **Data retention**: how long to keep attempts/answers, photos, audit logs? | Results & result cards permanent; attempt answers 7 y; photos while active + 7 y; audit 10 y | Phase 10 |
| Q-12 | Can an **institution user also be a Board user** (e.g. a teacher as Exam Setter)? | Yes via separate scoped role assignment; SoD rules prevent setting papers for exams where they register candidates | Phase 2 |
| Q-13 | **Registration fees/payments** in scope? | Out of scope v1 (not in brief) | Phase 1 approval |
| Q-14 | **Re-check / appeals** process after results? | Out of scope v1 except administrative reopen/re-score with audit | Phase 1 approval |
| Q-15 | **Mobile (phone) exam-taking** — Board policy default? | Disabled by default (centers use desktops/laptops/tablets) | Phase 7 |
| Q-16 | Board's annual revenue > USD 1M? (QuestPDF licence) | If yes, budget QuestPDF Professional licence, or I switch to an alternative | Phase 6 |
| Q-17 | **WhatsApp**: does the Board already have a verified Meta Business account & number? Templates (auth/password, admit card, result) need Meta approval — lead time ~1–2 weeks | Start Meta verification now, in parallel | Phase 6 |

## D. Explicitly out of scope for v1 (per brief §40 or not requested)

Webcam/AI proctoring, face verification, browser lockdown, screen monitoring, fees/payments, appeals workflow,
subjective/descriptive questions, SMS gateway, multiple Boards (SaaS), Urdu UI (content is supported).
