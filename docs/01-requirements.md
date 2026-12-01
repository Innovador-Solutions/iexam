# 01 — Requirements Specification

Source: Master Project Prompt (§1–§50) + stakeholder decisions (README). Requirement IDs are referenced by
tests and the traceability matrix built in later phases.

## 1. Actors

| Actor | Portal | Scope |
|-------|--------|-------|
| Super Admin | Console (separate app/host) | Platform-wide; invisible to tenants |
| Board Administrator | Board Portal | Whole Board: setup, users, settings |
| Exam Setter | Board Portal | Assigned courses/subjects/papers |
| Exam Checker | Board Portal | Assigned papers (not own) |
| Exam Registrar | Board Portal | Schedules, registrations, credentials, admit cards |
| Exam Controller / Assistant | Controller Portal | Live monitoring, incidents, results, exports |
| Center Invigilator (attendance staff) | Controller Portal (scanner view) | Assigned center/sitting |
| Institution Administrator | Institution Portal | Own institution & campuses |
| Factotum | Institution Portal | Own campus(es): students & registrations |
| Student / Candidate | Student Portal + Exam Portal | Self only |

## 2. Functional requirements (summary by module)

| ID | Module | Requirement |
|----|--------|-------------|
| FR-AUTH-01 | Auth | Staff sign-in with password + MFA (mandatory for Board roles & Super Admin; policy for institution roles) |
| FR-AUTH-02 | Auth | Lockout, password policy, session timeout, login audit, IP/device capture |
| FR-AUTH-03 | Auth | Candidate exam sign-in: Student ID + exam password; single active session |
| FR-SA-01..15 | Super Admin | Separate console; manage Super Admins (incl. grant/revoke), all tenants, settings, health, overrides — §5 |
| FR-USR-01..12 | Users | Create/edit/disable/lock/unlock/reset; assign roles with scopes (institution, campus, course, semester, exam) — §6 |
| FR-RBAC-01 | Authorization | Permissions are data (not code constants); roles configurable; default roles seeded (§7) |
| FR-ORG-01..05 | Org | Institutions, campuses, suspension, profiles, notification recipients |
| FR-ACA-01..08 | Academic | Courses (versioned, N semesters), semesters, subjects, course-subject mapping (§8) |
| FR-QB-01..10 | Question bank | 3 question types, images, Unicode, versioning, status workflow, tags/topics (§12) |
| FR-QB-IMP-01..14 | Import | 3 Excel templates, validation, preview, error report, transactional import, audit (§13) |
| FR-EXP-01..12 | Exam paper | Modular & Semester-End; weightage; difficulty mix; question rules; marking policy; paper mode (Fixed/Pool) (§9, §11) |
| FR-EXP-WF-01..06 | Paper workflow | Setter → Checker → Registrar; SoD; immutable snapshot; modification revokes approval (§14) |
| FR-SCH-01..08 | Scheduling | Registration window, exam window ≤ 24 h, last start time, eligibility, sittings, centers (§10) |
| FR-STU-01..09 | Students | Individual & bulk (Excel) registration, photo upload/validation, duplicates, approval (§15) |
| FR-REG-01..08 | Exam registration | Factotum submits, Registrar approves/rejects, eligibility validation, history, retakes (§16) |
| FR-CRED-01..07 | Credentials | CSPRNG exam passwords, hashed, delivery via Email/WhatsApp/printed slips, regenerate/resend (§19) |
| FR-ADM-01..07 | Admit cards | PDF, signed QR (opaque token), bulk, regenerate, email/WhatsApp (§17) |
| FR-ATT-01..07 | Attendance | QR scan, verify, mark PRESENT once, manual override with reason, statuses (§18) |
| FR-ENG-01..20 | Exam engine | Start validations, navigation, review flags, autosave + ACK, timer, submit, auto-submit, reconnect (§20–§25) |
| FR-RND-01..07 | Randomization | Per-candidate order & options, pool selection preserving structure, CSPRNG, stable snapshot (§22) |
| FR-RES-01..12 | Results | Immediate scoring, negative & partial marking, subject-wise, PASS/FAIL, grade bands, release policy (§26) |
| FR-RC-01..05 | Result card | PDF stored permanently, statement "This is a system-generated result sheet and requires no signature." (§27) |
| FR-NTF-01..08 | Notifications | Templated Email + WhatsApp, queue, retry, history, resend (§28, §38) |
| FR-RPT-01..12 | Reports | Role dashboards, Excel exports (async for large), tenant-filtered (§29, §30, §43) |
| FR-MON-01..06 | Monitoring | Real-time aggregated exam dashboard; incidents; time extensions (§31) |
| FR-AUD-01..03 | Audit | All §33 events, append-only, before/after values, reason |
| FR-CFG-01..06 | Settings | Board, exam, academic, security, email/WhatsApp, tenant settings (§41) |

The detailed acceptance criteria are §50 of the brief and are adopted verbatim as the system acceptance test list.

## 3. Non-functional requirements

| ID | Category | Requirement / target |
|----|----------|----------------------|
| NFR-PERF-01 | Concurrency | 10,000 candidates in progress simultaneously; designed for 15,000 headroom |
| NFR-PERF-02 | Latency | Exam API P95 < 500 ms, P99 < 1 s; autosave P95 < 300 ms (stretch) / < 500 ms (must) |
| NFR-PERF-03 | Login | Exam login P95 < 1 s at 10k logins / 5 min |
| NFR-PERF-04 | Start | Paper fetch P95 < 1 s at 10k starts / 5 min |
| NFR-PERF-05 | Submission | 10k submissions within 60 s; zero duplicates; result visible P95 < 2 s |
| NFR-REL-01 | Durability | **Zero loss of acknowledged answers** (verified by load test reconciliation) |
| NFR-REL-02 | Availability | 99.9 % monthly; 99.95 % during declared exam windows |
| NFR-REL-03 | Recovery | Zonal failure: RPO 0 / RTO < 5 min. Regional: RPO ≤ 5 s / RTO ≤ 1 h |
| NFR-SEC-01 | Security | OWASP ASVS v4 Level 2 (Level 3 controls for exam delivery & Super Admin) |
| NFR-SEC-02 | Isolation | Zero cross-tenant reads/writes (automated test suite per endpoint) |
| NFR-SEC-03 | Confidentiality | Answer keys never leave the server before submission |
| NFR-AUD-01 | Audit | 100 % of §33 events audited; audit immutable to application users |
| NFR-UX-01 | Accessibility | WCAG 2.2 AA for candidate portal; keyboard navigable exam UI |
| NFR-UX-02 | Devices | Exam UI: desktop/laptop/tablet, Chrome/Edge/Firefox/Safari last 2 versions; low-bandwidth tolerant (paper ≤ 150 KB gz w/o images) |
| NFR-MNT-01 | Maintainability | Module boundaries enforced by architecture tests; ≥ 80 % unit coverage on domain logic (scoring, distribution, timer, eligibility) |
| NFR-OPS-01 | Observability | OpenTelemetry traces/metrics/logs; health checks; alerting |
| NFR-I18N-01 | Text | Unicode (NVARCHAR) everywhere; RTL rendering of question content |

## 4. Conflicts & ambiguities found in the brief (and resolution)

| # | Conflict | Resolution |
|---|----------|------------|
| 1 | §11 Setter sets "examination date / start time" vs §7C Registrar "creates examination dates" | R-21: Registrar owns schedule; Setter configures paper (duration etc.) |
| 2 | "System Admin" (§6, §8) vs Super Admin (§5) | R-20: Board Administrator role |
| 3 | §19 "never reuse/never plaintext" vs "resend existing password" | R-12 / Q-05 |
| 4 | §24 "results calculated immediately; candidate sees result" vs §29/§14 "results released" | Per-exam release policy (confirmed) |
| 5 | §9 % of questions *and* % of marks per subject | Q-07 |
| 6 | §11 overall difficulty *and* per-subject difficulty | Q-08 |
| 7 | Bank questions carry marks; pool selection would produce varying totals | R-22 |
| 8 | §26 statuses only PASS/FAIL but absentees/disqualified exist | R-16 |
| 9 | §18 attendance statuses mix registration states (Registered/Approved) with attendance | Separate state machines (doc 05) with a derived "candidate status" for display |
| 10 | §10 24 h availability window vs supervised centers | Window still supported; centers usually run fixed sittings inside it (Q-01) |
| 11 | §22 "different question order for every candidate" — not mathematically guaranteed for small papers | Guarantee is probabilistic (CSPRNG); duplicates within the same sitting are detected and re-drawn for papers ≥ 10 questions |
