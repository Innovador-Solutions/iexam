# 12 — Hardening & Operations (Phase 10)

This document records the production-hardening work delivered in Phase 10: database-tier tenant isolation,
HTTP security controls, observability, health probing, the full-scale load profile, and the disaster-recovery
runbook. It complements [04 — Security & Multi-Tenancy](04-security-and-tenancy.md),
[08 — Performance](08-performance.md) and [09 — Deployment, Backup & DR](09-deployment-and-dr.md).

## 1. Row-Level Security — now extended to business & PII tables

RLS is the database-tier backstop behind the EF Core global query filters (defence in depth). It is driven by
two `SESSION_CONTEXT` keys set on every connection: `is_board` (bit) and `institution_ids` (comma list). A row
is visible when the session is Board-scoped **or** the row's `InstitutionId` is in the caller's list.

**Protected tables (`sql/0100_rls.sql`, FILTER + BLOCK-after-insert on each):**

| Schema | Tables |
| --- | --- |
| `org` | `Institutions`, `Campuses` |
| `reg` | `Students`, `AcademicMasterRecords`, `CourseEnrollments`, `EligibilityEvaluations`, `ExamRegistrations` |
| `res` | `Results` |

**Deliberately excluded**

- `sec.*` (Users, Roles, UserRoleAssignments) — read **before** a tenant context exists (pre-auth).
  Isolation is enforced in the application layer.
- `dlv.*` (exam-delivery hot path) — written/read almost entirely by the server-authoritative delivery and
  scoring backend; candidate ownership is enforced by the three-factor credential and the signed session
  token. Keeping the 10k-concurrent path free of a per-row predicate avoids a hot-path cost for no isolation
  gain. `res.SubjectResults` / `res.ResultCards` carry no `InstitutionId` and inherit isolation from their
  RLS-protected parent `res.Results`.

### 1.1 Every connection must carry context

A connection with **no** `SESSION_CONTEXT` is treated as non-Board with an empty institution list — it sees
**nothing**. The EF path sets context via `TenantSessionContextInterceptor`. The raw Dapper paths now do the
same through `TenantSessionContext.OpenAsync(...)`, used by the `Results`, `Monitoring` and `Delivery`
connection factories (all scoped, injected with `ITenantContext`):

| Host | `ITenantContext` | Effect on its Dapper connections |
| --- | --- | --- |
| `Api` (staff) | `HttpTenantContext` (caller's resolved scope) | RLS enforces tenant isolation on dashboards/reads |
| `ExamApi` | `SystemTenantContext` (Board) | Server-authoritative delivery/scoring; ownership enforced in-app |
| `Worker` | `SystemTenantContext` (Board) | Background scoring, card and notification drains |
| `Migrator` | `SystemTenantContext` (Board) | Schema + seed |

**Verification (dev DB):** a session scoped to institution A sees only A's `reg.Students`; scoped to B sees
only B's; a session with no context sees zero rows; a Board session sees all. End-to-end scoring (submit →
`res.Results` write → card → notification) passes with the Board-scoped Dapper path intact.

## 2. HTTP security controls (`iExam.Web/Security`)

- **Security headers** on every response (`UseIExamSecurityHeaders`): `Content-Security-Policy:
  default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'` (the APIs serve JSON only),
  `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`,
  `X-Permitted-Cross-Domain-Policies: none`, `Cross-Origin-Resource-Policy: same-origin`,
  `Cache-Control: no-store`, and `Strict-Transport-Security` on HTTPS. `Server` / `X-Powered-By` are stripped.
- **Login rate limiting** (`AddIExamRateLimiter`, `RequireRateLimiting("login")`): a fixed window of 10
  attempts/minute per client IP on the candidate three-factor logins (`/exam-api/v1/auth/login`,
  `/exam-api/v1/real/auth/login`) and the staff and Super-Admin console logins. Over-limit requests get `429`.
  Blunts password / exam-credential brute force without affecting legitimate sign-ins.

> TLS termination, the WAF, geo/IP rules and global rate rules live at Azure Front Door (see doc 09); the
> in-process limiter is the per-node backstop.

## 3. Observability & health (`iExam.Web/Observability`, `iExam.Web/Health`)

- **Metrics** — an `IExamMetrics` meter records attempts started/submitted, results scored (by outcome) and
  notifications sent, at the real lifecycle points in ExamApi and the Worker drains. OpenTelemetry collects
  ASP.NET Core + HTTP instrumentation and this meter; traces/metrics export over OTLP **only** when
  `OpenTelemetry:OtlpEndpoint` (or `OTEL_EXPORTER_OTLP_ENDPOINT`) is configured, so dev runs incur no exporter
  traffic.
- **Operational dashboards** (staff Api, permission-gated) — `/api/v1/monitoring/live` (attempt progress per
  live examination), `/results-summary` (pass/fail/grade distribution), `/health` (queue backlogs and stuck
  work). Tenant-scoped like everything else.
- **Health probes** — `/health/live` is pure liveness; `/health/ready` runs a real SQL Server `SELECT 1`
  readiness check (tag `ready`). Wire `ready` to the load balancer / orchestrator readiness gate.

## 4. Full-scale load profile

`tests/load/exam_full_10k.js` (k6, `ramping-vus`) models an exam window: warm-up → steep ramp → plateau at
10,000 concurrent candidates → drain, each VU running the real hot path (login → start → autosave loop →
submit). Thresholds gate a release: autosave p95 < 500 ms / p99 < 1000 ms, submit p95 < 2000 ms, error rate
< 1 %, and **zero** lost autosave ACKs. See `tests/load/README.md` for cohort seeding and run commands; archive
summaries under `docs/load-test-reports/`.

## 5. Disaster-recovery runbook

Targets (doc 09): **RPO ≤ 5 min**, **RTO ≤ 60 min**. Primary data store is Azure SQL Business Critical
(zone-redundant) with active geo-replication to the paired region; blobs are RA-GZRS; secrets in Key Vault.

### 5.1 Backups & what protects what

| Asset | Mechanism | RPO |
| --- | --- | --- |
| `iexam` SQL database | Automated PITR backups + active geo-replication | ≤ 5 min (geo-secondary) |
| `iexam_jobs` (Hangfire) | Automated PITR backups | ≤ 5 min |
| Result-card / document blobs | RA-GZRS replication | Near-zero |
| Secrets / keys | Key Vault with soft-delete + purge protection | n/a |
| Audit trail | In `aud` schema; per-day hash chain makes tampering evident; backed up with the DB | ≤ 5 min |

### 5.2 Regional failover (primary region lost)

1. **Declare** the incident; freeze deployments; post status.
2. **Database** — fail over the Azure SQL failover group to the secondary region (promotes the geo-secondary).
   Confirm the new primary is read-write.
3. **Compute** — point the Container Apps (api / examapi / worker) in the secondary region at the promoted
   database (Managed Identity, private endpoints); scale out to exam capacity.
4. **Front Door** — the origin group health probes shift traffic to the healthy region automatically; confirm
   `/health/ready` is green on the secondary before traffic is admitted.
5. **Workers** — verify the outbox dispatcher, scoring drain, card drain and notification drain are running
   (one active Worker set); check `/api/v1/monitoring/health` for backlog drain.
6. **Validate** — synthetic candidate journey (login → start → autosave → submit → score) + a results read.
7. **Communicate** restoration; begin root-cause.

### 5.3 Accidental data loss / bad write (no region loss)

1. Identify the time just before the bad change.
2. Restore the database to a new instance via **point-in-time restore** (PITR).
3. Reconcile: copy back only the affected rows, or repoint to the restored copy. The **immutable paper
   snapshots** and the **append-only audit chain** make it possible to prove what the correct state was.
4. Verify against the audit trail; resume.

### 5.4 Exam-in-progress resilience (no failover)

The server-authoritative timer, autosave-with-ACK and idempotent submit mean a candidate's node or network
blip loses no acknowledged answer: on reconnect the client resumes the same attempt, the deadline is unchanged,
and the expiry sweeper auto-submits anything past deadline. A single Worker outage delays scoring/cards/
notifications but loses nothing — the scoring drain picks up every finalized-but-unscored attempt on restart,
and the transactional outbox re-dispatches.

### 5.5 Drill cadence

Rehearse a full regional failover and a PITR restore at least **quarterly** and before each major exam window;
record actual RPO/RTO achieved and feed gaps back into this runbook.
