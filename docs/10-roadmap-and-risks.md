# 10 — Development Roadmap & Risk Register

## 1. Phases

Adapted from brief §47; the main change is that a **walking skeleton of the exam engine plus a 10k load spike
is pulled into Phase 2** (R-19). That risk should not wait until Phase 10.

| Phase | Scope | Exit criteria (demonstrable) |
|-------|-------|------------------------------|
| **1** ✅ Requirements & architecture | This pack | Approved + open questions resolved (2026-12-02) |
| **2** 🟢 Foundation + engine spike | Solution skeleton, CI, Docker dev env (SQL Server, Redis, Azurite, Mailpit), schemas & migrations, Identity (staff + platform admin), RBAC/scopes, tenant context + query filters + RLS, audit, settings, outbox, Hangfire. **Spike:** attempt/autosave/submit + k6 | **Delivered:** builds green; migration+RLS+procs+seed verified on SQL Server 2022; spike at 800 VUs — autosave p95 60 ms, 0 lost ACKs, 0 duplicate results ([report](load-test-reports/phase2-spike.md)); RLS cross-tenant read/write blocked; answer-key-leak test green. **Remaining for Phase 2 close:** staff MFA enforcement, full isolation/integration test suite at 10k on a staging SKU |
| **3** 🟢 Academic, students & **enrollment** | Academic module (courses/versions/semesters/subjects/mapping); students (CNIC keyed-hash + AES-GCM); **Course Enrollment + Academic Master Record; Matric document upload, OCR (`IDocumentExtractor` + stub) + manual Factotum verification/archival** (doc 11 §1–§3). **Delivered:** 13 tables migrated; enrollment workflow + verify/approve + archival verified live; corrections audited. **Remaining:** Excel student import, student photos, real OCR engine (needs client samples) |
| **3b** 🟢 **Eligibility engine** | 35.7-month rule (configurable, pinned convention `v1`/`v1-days`) + prior-pass; **immutable eligibility snapshot**. **Delivered:** 12 convention/evaluator unit tests green (worked example, boundary, month-end clamp, leap year, all-reasons); live HTTP flow shows 2024-04-04 ineligible / 2024-04-05 eligible with the exact reason; snapshot pins reg-date + matric-date so later exam-date edits can't change the decision |
| **4** 🟢 Question bank | 3 question types, versions, approval workflow (Draft→Submitted→Approved/Rejected) with SoD (checker≠setter), content-hash dedup; **ClosedXML templates (instructions + sample) + validate/preview/commit import + downloadable error report**. **Delivered:** 8 tables migrated; 12 new unit tests (content rules, order-independent hash, row validator); live flow imports 2 valid / rejects 1 invalid row with per-field errors, SoD blocks self-review (403). **Remaining:** question/option images upload, topic/tag management UI | Acceptance §50 Question Bank |
| **5** 🟢 Examinations | Papers (Modular/Semester-End/Comprehensive, Fixed/Pool), subject include/exclude, **Hamilton distribution + marks + availability validation**, Setter→Checker approval with SoD + **immutable snapshot (hash)**, scheduling (≤24h window invariants) + venue sittings, **eligibility-gated** registration + approval. **Delivered:** 13 tables migrated; 5 distribution unit tests (doc 07 examples); live flow — paper validate/approve freezes a 6-question pool, self-review blocked (403), exam published, modular register eligible→approved, final-year register correctly ineligible (prior-pass reason). **Remaining:** per-subject difficulty mix auto-propose UI, Fixed-list question picker, retake policy wiring (with Phase 8 results) | Acceptance §50 Examination |
| **6** 🟢 Credentials, admit cards, attendance | CSPRNG exam passwords (HMAC verifier + retrievable AES-GCM until close), admit-card PDF (QuestPDF) + signed QR (QRCoder), QR scan→PRESENT (idempotent) + manual override, notification queue (Email/WhatsApp/slip, pluggable senders + Worker drain). **Delivered:** 6 tables migrated; 9 new unit tests (credential crypto, QR sign/verify/tamper); live flow — issue+reveal match, admit-card PDF (54 KB, signed QR returned), scan marks PRESENT and rescan idempotent, forged token 400, Email+WhatsApp enqueued. **Remaining:** real SMTP/Meta senders + Meta template approval, bulk admit-card/slip batch, student photo on card | Acceptance §50 Attendance + credentials |
| **7** 🟢 Exam engine (real wiring) | Per-candidate paper generation from the approved snapshot (CSPRNG pool draw + option shuffle, structure-preserving), real three-factor login (exam + enrollment + CNIC + password) against student/registration/credential, attendance-gated start with server deadline, autosave (proven), heartbeat, submit+score on real tables, real auto-submit sweeper. **Delivered:** real SQL procs; 7 new unit tests (generation invariants — exact counts, distinct, option-order permutation, marks preserved, TF never shuffled, sectioned order); live flow — lock generated 1 paper from the 6-pool, 3-factor login, start fixed deadline, 4-slot paper (no keys), autosave, submit scored 1/4. **Remaining:** candidate React SPA UI, reconnect/session-supersede UX, incidents/time-extensions, display→canonical option translation on the server, bulk generation at 10k | Acceptance §50 Examination Engine |
| **8** Results | Scoring, policies, grade bands, **comprehensive overall-aggregate passing** (doc 11 §7), release, result cards, notifications, result exports | Acceptance §50 Results; comprehensive PASS on aggregate despite a low subject |
| **9** Dashboards & monitoring | Role dashboards, real-time monitor, reports, async exports, item analysis | Dashboards per §30/§31 |
| **10** Hardening & go-live | Security testing (ASVS, pen-test), full load suite A–H, chaos, DR drill, documentation & role manuals | Acceptance §50 Security + Performance |

Each phase ends with: what was built, architecture decisions, DB changes, source, install steps, test cases,
validation steps, completed/pending requirement list (brief §51).

## 2. Risk register

| # | Risk | Likelihood | Impact | Mitigation |
|---|------|-----------|--------|------------|
| 1 | Autosave write throughput / latch contention at 10k | M | H | Lean SP + batching; early spike (Phase 2); In-Memory OLTP fallback; SKU scale-up |
| 2 | Center connectivity failures on exam day | H | H | Client journal, offline indicator, incident suspend/extend, center readiness checklist & bandwidth test page; (offline server future — Q-04) |
| 3 | Insufficient question bank for Pool mode | H | M | Availability validation with pool factor; bank coverage reports per subject/difficulty |
| 4 | Question/paper leakage before exam | M | H | Least-privilege Setter/Checker scopes, no paper content before start, SAS-scoped images, audit of every bank/key read |
| 5 | Cross-tenant data exposure bug | L | H | 4-layer isolation, RLS, automated isolation suite in CI, pen-test |
| 6 | Credential leakage (shared passwords at centers) | M | M | Attendance + photo check before start, single session, per-candidate passwords, short validity |
| 7 | WhatsApp template approval / Meta verification delays | M | M | Start Meta onboarding now (Q-17); email + slips cover go-live |
| 8 | Email provider throttling at result time | M | L | Queue with rate-aware dispatch; result available on portal regardless |
| 9 | Third-party licensing (QuestPDF revenue threshold; MUI X Pro features) | M | L | Use MIT-only MUI X community features; confirm Q-16 |
| 10 | Scope size (25 modules) vs schedule | H | H | Phased delivery with acceptance gates; prioritise the exam-day critical path |
| 11 | Clock/timezone errors in windows | L | H | UTC storage, `TimeProvider` tests incl. DST-free PKT and boundary cases |
| 12 | Incorrect scoring (keys, partial policies) | L | H | Property tests, independent scoring oracle in load tests, key-correction & re-score workflow |
| 13 | Insider abuse by privileged users | L | H | SoD rules, two-person rule for Super Admin grants & overrides, immutable hash-chained audit, alerts |
| 14 | Regional Azure outage during exam | L | H | Failover group, journal replay, incident procedure |
| 15 | Under-provisioned production vs test | M | H | Staging = production SKU for load tests; scheduled scale-up runbook; synthetic probes |
| 16 | OCR mis-reads Matric certificate fields | H | M | OCR is advisory only; mandatory manual Factotum verification, low-confidence highlighting, cross-document discrepancy checks, audited corrections (doc 11 §2) |
| 17 | Decimal-month (35.7) convention disputes/edge cases | M | H | Documented convention pinned per decision (`ConventionVersion`); Board sign-off before production; immutable eligibility snapshot; leap-year/month-end unit fixtures |
| 18 | Eligibility decision changes after exam-date edits | L | H | Registration date & matric date **pinned** in the eligibility snapshot; evaluation never recomputed from live dates (doc 11 §4) |
| 19 | Student PII on uploaded certificates leaks | M | H | OCR runs in-tenant (Azure Doc Intelligence) or on-prem; images in locked/archived Blob with access logging; malware scan + re-encode on upload |

## 3. Requirements traceability

From Phase 2 onwards `docs/traceability.md` maps every brief §50 acceptance item → requirement ID → tests
(unit/integration/e2e/load) → status, and is updated at the end of every phase.
