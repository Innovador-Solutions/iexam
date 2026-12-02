# iExam — Phase 1: Requirements & Architecture Pack

Enterprise multi-tenant Examination Management & Online Assessment Platform for a Board of Examination,
its institutions and campuses, designed for **≥ 10,000 concurrent candidates**.

> Status: **DRAFT — awaiting approval before Phase 2 (Database & Backend Foundation).**

## Contents

| # | Document | Covers (Master Prompt §51 items) |
|---|----------|----------------------------------|
| 00 | [Decisions & Clarifications](00-decisions-and-clarifications.md) | Confirmed decisions, assumptions, **open questions needing your answer** (17) |
| 01 | [Requirements Specification](01-requirements.md) | Functional & non-functional requirements, conflicts found in the brief |
| 02 | [System Architecture](02-architecture.md) | Recommended architecture (1), technology choices, solution layout |
| 03 | [Data Model & ERD](03-data-model.md) | ERD (2), entity list & relationships (3) |
| 04 | [Security & Multi-Tenancy](04-security-and-tenancy.md) | Multi-tenant security architecture (4), role/permission matrix (5) |
| 05 | [Examination Lifecycle & State Machines](05-lifecycle-and-state-machines.md) | Lifecycle (6), exam state machine (7), candidate state machine (8) |
| 06 | [Examination Engine](06-exam-engine.md) | Randomization (9), autosave (10), server-authoritative timer (11), expiry policies |
| 07 | [Results & Marking](07-results-and-marking.md) | Result calculation (12), distribution/rounding algorithm, grades, retakes |
| 08 | [Performance & Load Testing](08-performance.md) | 10,000-candidate architecture (13), capacity model, load-test plan |
| 09 | [Deployment, Backup & DR](09-deployment-and-dr.md) | Deployment architecture (14), backup, RPO/RTO |
| 10 | [Roadmap & Risks](10-roadmap-and-risks.md) | Development phases (15), risks & mitigations (16) |
| 11 | [Enrollment, Eligibility & Comprehensive Exams](11-enrollment-eligibility-and-comprehensive.md) | Course enrollment, Matric OCR + manual verification, 35.7-month rule, comprehensive-exam aggregate passing (client finalized rules, 2026-12-02) |
| 12 | [Hardening & Operations](12-hardening-and-operations.md) | Phase 10: RLS extended to reg/res, HTTP security headers, login rate limiting, observability/metrics, health probes, 10k load profile, DR runbook |

Architecture Decision Records live in [`adr/`](adr/).

## Confirmed stakeholder decisions (2026-12-01)

| Topic | Decision |
|-------|----------|
| Frontend | React + TypeScript SPA(s) |
| Hosting | Azure, kept portable (containers, provider abstractions) |
| Exam venue | Supervised venues (campus or hired hall) from a reusable catalogue; QR attendance (PRESENT) required before start; Controller/Assistant sets each venue's exam time within the ≤24 h lifetime |
| Exam timing | Duration starts when the student clicks **Start Exam** (after a mandatory rules screen); candidate finishes with **End Exam** |
| Exam sign-in | Three factors: enrollment number + CNIC/B-Form + exam password/OTP |
| Evaluation overrides | Open & audited: Board always sees that an authorized override occurred; detail-visibility is restrictable; concealment of changes is not built |
| Paper model | Both **Fixed-shuffled** and **Per-candidate pool** — chosen per examination |
| Result release | Board setting per examination: *Immediate* (default) or *Held until release* |
| Tenancy | Single Board; Institutions (with Campuses) are tenants |
| Credential/notification channels | Email, WhatsApp (Meta Cloud API direct), printed slips via institution |
| Language | English UI; Unicode (incl. Urdu RTL) question content; PKT display time zone |
| Grading | PASS/FAIL always; optional Board-defined grade bands |
| Retakes | Configurable max attempts & result-selection policy |
| PDF library | QuestPDF Community (free) only — no paid libraries |

> Decisions refined 2026-12-02 (venue catalogue, timing, three-factor sign-in, evaluation-override governance,
> retrievable passwords) are detailed in [00-decisions](00-decisions-and-clarifications.md).
| Phase 1 output | Markdown in repo (this folder) |
